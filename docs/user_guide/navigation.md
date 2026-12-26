# Links, Contents, and Bookmarks

A PDF file that is read on a screen should be easy to move around in, and one that is printed should say where to look.
PrintMark makes the headings, figures, and tables of a document into destinations, links between them, a table of
contents, lists of figures and tables, and a bookmark outline for the PDF viewer.

## Links

A link is clickable in the PDF file. The text of the link keeps the link style of the theme, which is blue and
underlined by default. These targets are followed:

| Target | Example | Result |
| ----------------------------------- | -------------------------------- | ------------------------------------------- |
| A web or mail address | `[Docs](https://example.com)` | An external link; `http`, `https`, and `mailto` |
| A heading of the same file | `[Setup](#setup)` | A jump inside the PDF file |
| A heading of another file | `[Storage](b.md#storage)` | A jump inside the PDF file |
| A file of the document | `[Next chapter](b.md)` | A jump to the first heading of that file |
| A file outside the document | `[The script](../tools/build.ps1)` | An external link with `link-base-url` |

A bare address such as `https://example.com` and an address in angle brackets are links too. A link with no text shows
its address.

### Links Between Files

The path of a link to a file is relative to the Markdown file that holds the link, and it names a file by its real path,
so `sub/../b.md`, another letter case on Windows, and a symbolic link all name the same file. A link to a file of the
document, with or without an anchor, becomes a jump inside the PDF file, so Markdown that links its files for a
repository viewer works unchanged in the PDF file. A query such as `?plain=1` is ignored. A link is the text that you
wrote and nothing more: PrintMark does not append a reference such as "(Section 3.2, page 14)" to a link to another file
or heading in this release. If the printed copy needs the section or the page, write it into the text of the link.

A link to a file that is not part of the document needs a place to point at, because a printed page cannot open a file.
Set `link-base-url` in the project to an absolute `http` or `https` address without a query or a fragment (no `?` and no
`#`; such an address is an error), and the path of the file, relative to the project folder, and its anchor, are
appended to it:

```yaml
link-base-url: https://github.com/example/orchid/blob/main/
```

With it, `[the script](../tools/build.ps1)` in `notes/a.md` links to
`https://github.com/example/orchid/blob/main/tools/build.ps1`. Without it the link text is written without a link and a
warning explains why (`PM0006`); with `--strict` it is an error. The library offers the same as
`CompileOptions.LinkBaseUrl`.

A file outside the project folder works too: the base address stands for the project folder, so the path is resolved
against it as a relative reference and `../` steps up from it, whether or not the file exists. With
`link-base-url: https://example.com/repo/docs/proj/`, `[Samples](../other/README.md#install)` links to
`https://example.com/repo/docs/other/README.md#install`. A step above the top of the web address stops at the top. The
link text is still written without a link, with `PM0006`, for an empty target, a target that starts with `/` or `\`, a
drive letter, another scheme, and the project folder itself, also when the target is written with percent escapes
(`%2F`, `%5C`, `%3A`).

### Anchors

An anchor is the name of a heading in a link. PrintMark makes anchors the way GitHub does, so links that work in a
repository viewer work in the PDF file:

- The text of the heading is turned into lower case, and letters, digits, underscores, and hyphens are kept.
- Spaces become hyphens, and every other character is dropped. Runs of hyphens are not merged.
- A repeated anchor in one file gets `-1`, `-2`, and so on, in order of appearance.
- A heading with nothing to keep gets the anchor `heading`.

`## Release Checklist` has the anchor `release-checklist`. A custom identifier replaces it:
`## Release Checklist {#checklist}` has the anchor `checklist`, and the automatic anchor still finds it. A link that
differs from an anchor only in letter case also finds the heading.

A link to a heading that does not exist, to a file that has no headings, or to an anchor that is not in the file is
reported (`PM0028`) and its text is written without a link. It is a warning, and an error with `--strict` or `strict:
true`, in plain Markdown files as well as in a project, so a build can refuse a document with a broken link.

### Anchors in Other Files

In Pandoc, all the input files become one document and the identifiers of their headings are one set, so
`[the setup chapter](#setup-steps)` may name a heading that is written in another file. PrintMark follows that rule:
when the link names no heading of its own file and exactly one heading of the other files of the document has the anchor
(the automatic anchor, a custom identifier, or the automatic anchor of a heading with a custom identifier), the link
jumps to that heading, with no message. A heading of the file itself always wins. When two or more other files have the
anchor, the link is not resolved: its text is written without a link (`PM0028`, as before), and a second report
(`PM0043`, a warning, and an error with `--strict`) names the files and the first one in document order, the file that
Pandoc would link to, so write `b.md#setup-steps` to choose one. A link
that names a file (`b.md#anchor`) never looks in other files.

A document that Pandoc builds this way, and that has the same heading in several files, can keep its links as they are:
set `x-printmark: {anchors: first}` in the Pandoc defaults file (see *Importing Pandoc Defaults*), and a link to an
anchor that several other files have goes to the first of them in document order, with no report. The heading of the
link's own file still wins, and `document-wide-links: false` turns the whole rule off. The key is for imported Pandoc
definitions; a native `printmark.yaml` has no such key and writes `file.md#anchor`.

The rule is on by default, also for Pandoc defaults files and for plain files. Set `document-wide-links: false` in a
native project to turn it off, so that `#anchor` names only the headings of its own file, as in a repository viewer.

### Destinations in the PDF File

Every heading, and every figure, table, or numbered equation that has a caption or a number, is a named destination of
the PDF file. The name is built
from the position of the file in the document and the anchor, not from the name of the file, so the same content gives
the same PDF file wherever the project is stored. The links, the table of contents, and the bookmarks all use these
destinations.

## Table of Contents

A part with `kind: toc` is a generated table of contents. It lists the headings of the whole document, with their
section numbers when headings are numbered, a leader, and the page label of the page that the heading is on (a number
that the theme gives a `suffix`, such as the point of "1.", is printed in the entry as in the heading):

```yaml
parts:
  - {id: contents, kind: toc, title: Contents, depth: 3, start: next}
```

Every entry is one clickable area that jumps to its heading, and the whole entry is tagged as a table of contents item.
The page label is the label that the page prints, so Roman pages show `iv` and a prefixed run shows `A-2`. The page
numbers depend on how many pages the contents take, so PrintMark lays the document out again until they settle, at most
five passes. When they do not settle, the numbers of the last pass are printed and a warning says that some may be off
by a page (`PM0029`).

The `depth` of the part, then `toc.depth` of the project, then `navigation.toc.depth` of the theme (3 by default),
choose how many heading levels are listed. The title comes from the `title` of the part, then `toc.title` of the
project, then `navigation.toc.title` of the theme, then "Contents". The title is a heading of its own that is not
listed. A contents part that finds no heading is reported as a note (`PM0030`) and prints only its title.

### The Look of a Table of Contents

The theme styles the entries. Level `n` uses the style `toc-n` (`toc-1` to `toc-6`), and the title uses `toc-title`;
without them, level 1 is the body style in bold and the title is the `h1` style. The titles of a list of figures and a
list of tables use `toc-title` too, unless `list-title` (or `list-of-figures-title` or `list-of-tables-title`) styles
them, see *The Title of a Generated Part* in *Themes*. The `navigation.toc` key of the theme
sets the rest:

| Key | Meaning |
| ------------ | ---------------------------------------------------------------------------------- |
| `depth` | The deepest level that a contents part lists when it names no depth, 1 to 6; default 3 |
| `leader` | A character (a space for none) or a map with `glyph` and `spacing`; default `.`, see below |
| `indent` | How far each level is indented more than the one above, in points; default 14 |
| `page-gap` | The least space between the end of an entry and its page label, in points; default 6 |
| `title` | The title when neither the part nor the project names one |
| `page-numbers` | `true` (default) prints the leader and the page label; `false` prints neither (also in the lists) |
| `connector` | `none` (the default), or a map with `style`, `color`, `levels`, and glyph or width and length |
| `number-gap` | The width of the column that holds the numbers, so where the titles start, see below |

```yaml
navigation:
  toc: {depth: 2, leader: ".", indent: 16, page-gap: 8, title: Table of Contents}
styles:
  toc-1: {bold: true, space-before: 8}
  toc-2: {size: 9.5}
```

With `page-numbers: false` an entry is its number and title only, the title may use the whole width, and the entry is
still one link to its heading. The `indent` of a style `toc-1` to `toc-6` is a different setting: it is the offset of
the entries of that level from the left edge of the text, in points from 0 to 400, and it replaces the step of the level
(the `indent` of `navigation.toc` times the level less one) for that level. A level whose style has none keeps the step.
The title style `toc-title` has no offset.

`number-gap` is the distance from the start of the number of an entry to the start of its title. Without it the numbers
of one level have a column as wide as the widest number of the level and 0.6 times the size of the text, and the titles
of the level start after it. With `number-gap: 40` the titles of every level start 40 points from their numbers, and a
title that wraps hangs there. It is one length, or a list of one to six lengths, one for each level (the last serving
the deeper levels), each from 0 to 200 points in an absolute unit (`pt`, `mm`, `cm`, or `in`). A gap that is narrower
than the widest number of a level needs does not narrow the column below the widest number and one space of the entry
text, so the titles of one level always line up, each one space after its number at the least, and `number-gap: 0` is
the closest that the titles can stand (closer than the 0.6 times the size of the text of a contents without the key).
A level whose entries have no numbers keeps the column that the gap states for it (there is no number to keep clear of).
The page labels stay at the right edge. A gap in `%` or `em`, a negative gap, a gap above 200 points, and an empty list
are errors (`PM0012`) with the file and the line.

```yaml
navigation:
  toc: {number-gap: [30, 44, 58]}
```

A connector draws a mark before the number of the entries of some levels, for example a corner that shows how an entry
hangs below its parent. Its `style` is `glyph` (the default) or `line`. The `color` is a color or a `$palette` name and
colors the connector mark (the glyph, or the hairlines) and is the color of the entry text when it is not written; the
number and the title of the entry keep the color of their `toc-N` style. `levels` is a list of levels from 1 to 6, one
level, or `all`, and is the levels 2 to 6 when it is not written. The connector applies to the table of contents only,
not to the lists.

A connector of the style `glyph` draws one character, and a space, before the number. The `glyph` is required and is one
printable character (see below); the wrapped lines of a long title start after it. The connector is part of the link of
the entry.

```yaml
navigation:
  toc:
    page-numbers: false
    connector: {glyph: "└", color: "#2F6B3A", levels: [2, 3]}
styles:
  toc-1: {text-transform: uppercase}
  toc-2: {indent: 24}
  toc-3: {indent: 48}
```

A connector of the style `line` draws the corner as two hairlines instead, with no character, so it has no `glyph`. Its
`width` is the thickness of the hairlines (0.1 to 5 points, 0.5 by default) and its `length` is the length of the
horizontal one (1 to 100 points, the size of the text of the entry by default); both are absolute lengths. The number
and the title start after the `length`, and the wrapped lines of a long title hang there. For the first line of each
entry of a listed level, the horizontal hairline (the tick) starts at the left edge of the entry (the indent of its
level) and stands 0.26 times the size of the text above the baseline, and the vertical hairline (the stem), of the same
thickness and at the same left edge, runs from the bottom of the entry above (over the space between the two entries)
down to the tick. When another entry of the same level follows, the stem runs on to the end of the entry and through the
entries below it that are of a deeper level, so the entries of one level hang from one line, which ends at the tick of
the last of them. At the top of a page the stem starts at the top of the entry. A wrapped line has no tick. They are
drawn as decoration, so the entry stays one link and the text that a reader of the file finds has no mark in it.

```yaml
navigation:
  toc:
    connector: {style: line, color: $rule, width: 0.5pt, length: 8pt, levels: [2, 3]}
```

The figure shows the same entries without a connector, with a glyph connector on the second level, and with the hairline
connector of the example `line-connector` of the help card `printmark help theme toc`.

![Three lists of contents entries: without a connector, with a green corner glyph before each second-level number, and
with second-level entries that hang from a thin gray line](gallery-toc-connectors.png)

`width` and `length` belong to the style `line`, and `glyph` to the style `glyph`; the other is an error (`PM0012`),
as is any style but `glyph` and `line`, a `width` or `length` outside its range, or one in `%` or `em`.

The characters of a glyph connector must be in the font of the entry (the font of the `toc-N` style, which is a bundled
font unless the theme names its own) or in a face of the fallback chain, or PrintMark replaces the glyph and says so
(`PM0035`). A wrong value of
any of these keys, such as a glyph of two characters, an empty list of `levels`, or an indent of 500, is an error
(`PM0012`) with the file and the line; every wrong key of the connector is reported, and the connector stays as it was
before (off for the built-in theme).

The leader is the character that fills the space between the title and the page label, and it ends at the same place on
every entry (one page gap before the widest page label). Written as one character it is that character and a space, as
many times as fit. Written as a map it can also state the distance from one character to the next:

```yaml
navigation:
  toc:
    leader: {glyph: ".", spacing: 0}
```

The figure compares three leaders on the same contents page: the default dots, dots that stand 4 points apart, and no
leader and no page numbers at all (`page-numbers: false`).

![Three lists of contents entries with different leaders: dots with a space between them, dots spaced 4 points apart,
and entries without a leader or page numbers](gallery-toc-leaders.png)

`glyph` is one printable character (the dot when it is not written; a space for none). "One printable character" is
exactly one Unicode character, so a character outside the basic plane counts as one; it is not a control or format
character (such as a tab, a zero-width space, or a soft hyphen), not white space (such as a no-break space, but the
plain space that means no leader), and not an unassigned or private-use character. The same rule applies to the `glyph`
of a connector. `spacing` is an absolute length from 0 to 50 points: the distance from the start of one glyph of the
leader to the start of the next. It is never less than the width of the glyph, so the glyphs never overlap, and
`spacing: 0` is the tightest leader, a solid row of glyphs that touch one another (dots for the dot); a larger value
spaces them out. Without `spacing` the leader is the glyph and a space, as before. A glyph that the font of the entry
lacks is replaced and reported like any other character. A `spacing` in `%` or `em`, a negative one, one above 50
points, a `glyph` that is not one printable character, and any other key of the map are errors (`PM0012`, and `PM0013`
for an unknown key) with the file and the line.

The style of the entries and of the title can also say `text-transform: uppercase` or `lowercase`, see *Themes*. The
change applies to the title of the entry (and of the part), not to its number or to its page label; an entry of a list
keeps its label ("Figure 3:") as it is. The title style starts from the `h1` style, so it follows an uppercase `h1`
unless `toc-title` says `text-transform: none`.

### Leaving a Part Out of the Contents

A content, signatories, or revisions part with `toc: false` is not listed in the table of contents. The part stays in
the document, keeps its numbering, its destinations, and its place in the bookmarks, and links to its headings keep
working; its figures and tables are still listed in the lists of figures and tables. For example, a revision history
that belongs at the end of a document but not in its contents:

```yaml
parts:
  - {id: contents, kind: toc}
  - {id: body, files: [guide.md], start: next}
  - {id: history, kind: revisions, start: next, toc: false}
```

The key is `true` when it is not written. A cover, a back cover, a table of contents, or a list has no headings to leave
out, so the key there is an error.

## Lists of Figures and Tables

A part with `kind: list-of-figures` lists the figures that have a caption, and `kind: list-of-tables` lists the tables
that have one. An entry shows the label and the number ("Figure 3: Boot timing"), a leader, and the page label (with
`navigation.toc.page-numbers: false` it shows the label, the number, and the title only), and is a link to the figure or
table. A figure with no caption, which is decoration, and a table with no caption are not listed.
The captions are numbered in the order of the document ("Figure 1", "Table 1"), and the label text and the numbering
come from the `figure` and `table` styles, see *Themes*.

```yaml
- {id: tables, kind: list-of-tables, title: List of Tables}
- {id: figures, kind: list-of-figures, title: List of Figures}
```

The default titles are "List of Figures" and "List of Tables". Consecutive generated parts share one page unless one of
them has `start: next`, so a contents page can be followed by its lists on the same page. A list that finds nothing is
a note (`PM0030`).

## Bookmarks

The PDF file gets a bookmark outline, which a viewer shows as a navigation pane, built from the headings in document
order. A bookmark is plain text, so a heading with TeX math has its math as typed, such as `The $x^2$ law`; the table of
contents and the lists draw the math of a heading or caption like the heading does. The `navigation.bookmarks` key of
the theme controls it:

| Key | Meaning |
| ------------- | ----------------------------------------------------------------------------------- |
| `enabled` | `true` (the default) writes the outline; `false` leaves it out |
| `depth` | The deepest heading level that gets a bookmark, 1 to 6; default 6 |
| `open-depth` | The deepest level that is expanded when the file opens, 0 to 6; default 1; 0 collapses all |

```yaml
navigation:
  bookmarks: {enabled: true, depth: 3, open-depth: 1}
```

The heading of a table of contents or a list is not a bookmark, and a bookmark shows the section number of its heading
when headings are numbered. The bookmark of an appendix shows its label, such as "Appendix A Pinned toolchain" or
"A.1 Compiler".

## Appendices

Regulated and technical documents put appendices after the body, lettered A, B, C with sections A.1 and A.2. Two ways
start them, and both need heading numbers (`heading-numbers: {enabled: true}`, see *Project Files*):

- A part with `appendix: true` makes every heading of the part an appendix heading. A project can hold several appendix
  parts; the letters go on from one to the next.
- A level-1 heading that ends in `{.appendix}` (or `{#id .appendix}` with an identifier) starts the appendices there and
  stays in effect to the end of its part, like `\appendix` in LaTeX. The class is only for level-1 headings; on another
  level it has no effect and is reported (`PM0042`).

```yaml
parts:
  - {id: contents, kind: toc}
  - {id: body, files: [guide.md], start: next}
  - {id: annex, files: [limits.md, tools.md], start: next, appendix: true}
```

Each level-1 heading of an appendix part is the next appendix ("Appendix A", "Appendix B"), its sections are A.1 and
A.2, and below them A.1.1. The contents lists the appendices after the body with the same labels, the bookmarks have the
same titles, a running header that shows the section number shows the label, and a screen reader and a search read
"Appendix A Title" as the heading. The prefix and the style of the letters are theme settings, see *Themes*.

The mark is not part of the heading text, and it does not change the anchor of the heading: `# Limits {.appendix}` is
reached with `[limits](#limits)` like any other heading. The numbers of tables and figures do not change in an appendix:
the counters of the document go on, so the first table of an appendix after three tables in the body is "Table 4", not
"Table A.1". With heading numbers off, or in a part with `numbered: false`, the marker has no effect and `PM0042` says
so (a warning, also in a strict project).

## Page Labels

When a project writes `page-runs`, the PDF file also records page labels, so the page list of a viewer shows the number
that the page prints (`iii`, `A-2`, `14`) instead of its position in the file. See *Page Templates and Numbering*.
