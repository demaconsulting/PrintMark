## PandocPreprocessor

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The PandocPreprocessor unit rewrites the ordered list markers that Pandoc writes and Markdown does not know, and stands
in a placeholder for the Pandoc tables, before the Markdown parser reads a source. Its source files are
`PandocPreprocessor.cs` and `PandocPreprocessor.Tables.cs` (a partial of the same class); they hold the static class
`PandocPreprocessor`, the result record `PandocPreprocessed`, the style record `PandocListStyle`, and the table records
`PandocTable`, `PandocTableRow`, and `PandocTableProblem`.

### Purpose

Pandoc documents number lists as `(a) one`, `a) one`, `iv. four`, `(1) one`, and `#. one`. Markdig reads such a line as
text, so the items of the list merge into one paragraph and the markers are printed in it. The unit finds the lists by
the Pandoc rules and replaces each marker by an ordinary one, so that Markdig builds the list. The style that the
rewriting hides (the kind of the numbers, what surrounds them, and the value of the first one) is recorded for the
Markdown parser, which puts it on the list of the document model. The unit knows nothing of Markdig, the document model
(except the two enumerations of the list style and the column alignment), or layout.

The same pass finds the tables that Pandoc writes with dashes and spaces. Markdig reads a simple table as a paragraph, a
rule, and indented code, and the line of dashes under a row turns the row into a heading. The unit cuts such a table
into cells itself and puts one placeholder line in its place.

### Data Model

`PandocPreprocessed` is an immutable record: the `Text` that Markdig parses, and `Lists`, a read-only dictionary from
the one-based line of the first item of a list to its `PandocListStyle` (numbering, delimiter, and start value). The
text is the same string object as the input when nothing was rewritten. `Tables` is a read-only dictionary from the
number in a placeholder to a `PandocTable`, and `Problems` a list of `PandocTableProblem` (the one-based line and the
reason) for text that looks like a table and is none; both are empty for a text without tables.

`PandocTable` holds the line where the table starts, the `ColumnAlign` of every column, the relative widths of the
dashes (fractions of all the dashes), whether it is a multiline table, the length of its longest line, an optional
header `PandocTableRow` (null for a headerless table), and the body rows. A `PandocTableRow` has the line of its first
line and the text of its cells (the lines of a multiline cell joined with one space; an empty cell is the empty text).

A private `Marker` record describes a list marker that was read from the start of a line (the kind of list, its
position and length in the line, the numbering, the delimiter, the value, the letters or digits, and the column at which
the text of the item starts). A private `OpenList` describes a list that is open while the lines are read: the column of
its markers, the column of its text, the marker of its first item, the delimiter that Markdig sees for its items, the
value of the last item, and the kept back work of a tentative list (null once the list is certain).
A private `Shape` (in the table file) holds what the analysis found out about the lines of one table: the indexes of its
header lines and of the lines of every row, the dash groups that give the columns, whether it is a multiline table, and
a problem when the text is table-like and fits no form.

### Key Methods

#### PandocPreprocessor.Run(text)

Reads the text line by line (line breaks may be `\n`, `\r\n`, or `\r`) and rewrites the markers in a copy of the
characters. A text without a closing parenthesis, without a period, and without two dashes in a row holds no marker and
no table and is returned at once.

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
- **A list that could be a sentence is tentative.** Pandoc reads a paragraph that starts with `(a) is a sentence.` as a
  list, and the owner of the library requires that ordinary prose is never turned into a list, so a marker that could
  just as well start a sentence (a letter, a roman numeral, or a number in parentheses, with any delimiter) starts a
  *tentative* list: the rewriting and the style record of it, and of every list nested in it, are kept back (`OpenList.
  Deferred`, done through `Apply`). The list becomes a list (`Confirm`) when a second item of the same kind follows it
  at the same indent (the column of the first marker) with the same delimiter and the next value (`ValueIn` tells the
  value of a marker in the numbering of the list: `v` is 5 in a roman list and 22 in an alphabetic one); then the kept
  work is done (or, inside another tentative list, handed to it). A tentative list that ends first (a blank line and
  a line that is not part of it, another kind of marker at its place, another indent, a value that is not the next one,
  or the end of the text) is dropped with its kept work, so the text is exactly as written, nothing is recorded, and
  nothing is reported. A list written with the automatic marker `#.` or `#)` is never the start of a sentence and is a
  list on its own. `1.` and `1)` are Markdown and are never rewritten.
- Another item of the open list at the same place continues it when it has the same delimiter and family: the first
  item decides whether the list is numbers, lower or upper case letters, or lower or upper case roman numerals, and a
  later marker fits when it is the same numbering, or a single letter in an alphabetic list, or a roman numeral in a
  roman list (so `v` and `x` belong to a roman list, and `i` to an alphabetic one). The automatic `#` continues an
  ordinary numbered list with the same delimiter, or a list that began with `#`. Once a list is certain, later items
  do not need to count on (as in Pandoc, only the first value counts).
- A marker of another kind at the place of an item ends that list, and a new list starts when the rules above allow it.
- Lists nest by the columns: a marker at or beyond the text column of an open item is a list inside that item.

A rewritten marker is `1.` or `1)`, padded with spaces to the width of the marker it replaces, so that the text, the
lines, and the column of everything after the marker are unchanged. The delimiter is the one of the style (a period for
`.`, a parenthesis for `)` and for the parentheses of `(a)`), except that a Pandoc list that takes the place of a
numbered list that was rewritten gets the other delimiter when both would be the same, because Markdig joins two lists
that follow each other with the same delimiter. The style of a list is recorded under the line of its first item. `1.`
and `1)` lists that are written the ordinary way are never rewritten.

#### Tables (PandocPreprocessor.Tables.cs)

The scanner tries to read a table at a line that follows a blank line (or starts the text), is not code, a list marker,
a fence, a comment, a block quotation, or a heading, and either is a line of dashes or has a line of dashes under it.
Lines are indexed once, and their text is read with the tabs expanded to four-column tab stops and without trailing
white space. A line of dashes is a line of dashes and spaces with at least one dash; its dash groups are the runs of
dashes. A line of dash groups can give the columns of a table when it has at least two groups and one of them is longer
than one dash (a line of single dashes such as `- - -` is a horizontal rule, and a single group is a rule or the
underline of a heading).

The forms are told apart as follows:

1. **Simple table with a header.** The line is not a line of dashes and the line under it is a line of dash groups. The
   rows are the lines after it up to a blank line or a line of dashes; a closing line of dashes ends the table and a
   blank line ends it too. A table without a row is a problem.
2. **A table that starts with a line of dashes.** The unit looks for the next line of dashes below it. When a blank line
   lies between them, or when the line of dashes is followed by a blank line or the end of the text, it is the closing
   line: the top line must give the columns (a single group is a rule, not a table), and the lines in between are the
   rows of a **headerless table** (a **multiline** one when blank lines separate them, with every blank line starting
   a new row). Otherwise the lines in between are the header, the line of dashes under them must give the columns, and
   the rows run to the next line of dashes, which must exist: a **multiline table with a header**. The rows are
   separated by blank lines; when there is no blank line between them every line is a row, except in a multiline table
   with a header, where a line whose first column is empty and that has text in another column continues the row above
   (`AddRows`, `ContinuesRow`). Pandoc itself reads all the lines between two blank lines as one row, so this is a
   deliberate superset that matches the way such a table is written; blank lines still decide when there are any, and a
   headerless or simple table keeps one row for every line.
3. A top line of dash groups that fits neither (no closing line, no row, a header that is not followed by dash groups)
   is a problem. A top line that is a single group of dashes and fits no form is nothing: it is a rule, or the line
   under a heading.

The columns are cut at the middle of the gap between two dash groups (a gap of one column is cut before the gap); the
text of a column is trimmed, the last column runs to the end of the line, and a line that is shorter than the dashes has
empty cells. A word that touches both sides of a cut (the characters before and after it are not spaces) means the text
is not aligned with the dashes, and the table is a problem: the check keeps a cell from being cut in the middle of a
word. The lines of a multiline cell, and the header lines of a multiline table, are joined column by column with a
space.

The alignment follows Pandoc: the left end and the right end of the text of a column in the header lines are compared
with the dashes of the column (without a header, the lines of the first row decide). Text that starts at or before the
dashes and ends at or after them is flush with both and gives the default; text flush with one end aligns to that end;
text flush with neither is centered; a column without text has the default. The relative widths are the lengths of the
dashes of the columns over their sum, and the longest line is measured with its indent. The parser uses the widths for a
multiline table and for a table with a line of more than 72 characters (the rule of pipe tables).

A table is replaced by one placeholder line followed by empty lines: the placeholder is a private-use code point,
`PMTABLE:` and the number of the table, and the same code point, written at the indent of the first line of the table,
and the other lines of the table become empty lines with their own line breaks, so that the text keeps its lines. The
scanner then goes on after the last line of the table, and the next lines are read as after a paragraph. Markdig reads
the placeholder as a paragraph that holds one literal. Text that is table-like and fits no form is not changed: its
first line and the reason are added to the problems, and the scanner goes on as before, so that the rest of the text is
read by the rules of lists.

#### PandocPreprocessor.TablePlaceholder(number) and TryReadTablePlaceholder(text, number)

Make the text of the placeholder of a table, and read it back from the text of a paragraph (the marks, the name, and a
number, and nothing else). Both are internal and used by the unit and the MarkdownParser unit.

#### PandocPreprocessor.TryReadRoman(letters, value)

Reads a roman numeral from 1 to 3999 in either case, in the usual form: the values are taken from the greatest down with
the limits of the usual notation (`M`, `C`, `X`, and `I` three times at most, `D`, `L`, and `V`, and the subtractive
pairs once). The method is internal and used by the unit only; the layout has its own writer of numerals.

### Error Handling

The unit has no failure other than a null argument (`ArgumentNullException`): any text, however odd, is a valid input,
and a line that is not a marker is left as it is. It has no diagnostics of its own: the rewriting is a faithful reading
of the Pandoc rules and an ambiguous line stays text, which never changes what the author wrote. Text that looks like a
table and is none is returned as a `PandocTableProblem` and reported by the MarkdownParser unit as `PM0050`.

### Determinism and Thread Safety

The result depends on the text alone: there is no clock, culture, randomness, or shared state, no regular expression,
and the work is linear in the length of the text. The class is static and stateless, and each call has its own scanner,
so it may be called by several threads at once.

### Dependencies

- **DocumentModel**: the `ListNumbering` and `ListDelimiter` enumerations of the list style and the `ColumnAlign`
  enumeration of the table columns.

### Callers

The MarkdownParser unit calls `PandocPreprocessor.Run` for every source before Markdig parses it, reads the styles when
it converts a list, converts a paragraph that holds a placeholder to the table, and reports the problems.
