## Navigation

![Navigation Structure](NavigationView.svg)

The Navigation subsystem lets a reader move through a document and lets links written for a repository viewer work in
the PDF file. Its source folder is `Navigation/`. It owns the rules that name things (the anchors of headings and the
names of destinations) and the knowledge of which files make up the document; the lists, bookmarks, and page numbers
that rest on those names are produced by the layout and rendering stages.

### Overview

The subsystem has two units:

- **AnchorSlug**: the GitHub-compatible anchor of a heading, the `{#id}` custom identifier, and `AnchorTable`, which
  hands out unique anchors for the headings of one file in document order and finds a heading from an anchor.
- **LinkTargets**: the set of input files of the document, with the base address, root folder, and strict-mode setting
  that decide what a link to a file or anchor that cannot be followed does.

The behavior that the reader sees is spread over several stages, and this subsystem is the place where it is described
and verified as a whole:

- **Anchors and links.** The parser (see *MarkdownParser Design*) numbers headings with one `AnchorTable` for each
  input file, in the order of the files, and resolves each link with `LinkTargets` and the tables: a link to an anchor
  of the same file, a link to another input file (with or without an anchor), or a link to a file outside the document.
  Its results are the `Destination` of a heading or link and the diagnostics.
- **Destinations and bookmarks.** The paginator (see *Paginator Design*) defines one named destination for each heading
  and each caption and builds the outline from the headings; the renderer (see *PdfRenderer Design*) writes them as
  named destinations, bookmarks, and link annotations.
- **Captions and lists.** The block layouter (see *BlockLayouter Design*) numbers captions of figures, tables, and code
  listings (each kind in its own series) and records those of figures and tables as navigation marks (`NavMark`); the
  same stage lays out the table of contents and the lists of figures and tables from those marks.
- **Settled page numbers.** The paginator repeats the layout of a document with a table of contents until the page
  labels that the table prints are the labels the pages really have.
- **What the contents list.** A part whose project says `toc: false` leaves its headings out of the table of contents;
  its destinations, links, and outline entries are unchanged. A theme may print the contents without page labels, with a
  glyph before chosen levels (or a drawn hairline connector, below), with a leader of a stated spacing, and with an
  offset of its own for each level; an entry is a link in every case. The column of the numbers of each level may be as
  wide as a stated gap (`navigation.toc.number-gap`), so that the titles of a level start at that distance from the
  numbers and their wrapped lines hang there; the page labels stay at the right edge. The input and its contract are in
  *Interfaces*.

### Interfaces

Exposed (internal to the assembly): `AnchorSlug.Slug`, `AnchorSlug.SplitCustomId`, `AnchorTable`, `LinkTargets` with its
factories (`ForScope`, `ForNames`, `None`), `TryFindSource`, `MakeUrl`, and `IsValidBaseUrl`.

Consumed: the sources and the file scope of the Compiler and Shared packages (`MarkdownSource` for the names of the
inputs and `FileScope` for real paths). The destinations and navigation marks that the other stages produce are
described in their own designs.

The theme gives the contents one input of this subsystem, `navigation.toc.number-gap` (the bookmark and contents keys of
the `navigation` theme key are described in the *ThemeBinder Design*, and the stored value, `LevelGaps`, in the *Theme
Design*). Its contract, which the laid-out contents must satisfy and the tests of this subsystem check:

- **Form.** One length, or a list of one to six lengths, one for each level of the contents; the last one serves the
  deeper levels. Each length is an absolute unit (`pt`, `mm`, `cm`, or `in`) from 0 to 200 points. A percentage or an
  `em`, a negative length or one above 200 points, an empty list, a list of more than six, and a wrong member are errors
  (`PM0012`) with the file and the line, and the gap that was in effect before the key (none for the built-in theme)
  stays.
- **Meaning.** The gap is the distance from the start of the number of an entry to the start of its title in points, so
  the titles of one level start in one column and the lines of a wrapped title hang in that column.
- **Minimum.** The column is never narrower than the widest number of the level plus one space of the entry text, so a
  gap below that minimum (also for numbers of two or three digits, and a gap of 0) gives the minimum and a gap above it
  is kept; the title always stands one space after its number, as in a numbered heading. A level whose entries have no
  numbers has no minimum and keeps the gap that is stated for it.
- **Without the key.** The column is the widest number of the level and 0.6 em, which is a little wider than the
  minimum.
- **Page labels.** The gap does not move them; they end at the right edge of the content.

The theme gives the contents two more inputs, the style of the connector and the spacing of the leader, with these
contracts:

- **Connector.** `navigation.toc.connector` is the word `none` or a map with a `style` of `glyph` (the default: a glyph
  of the font before the number, as before) or `line`. A drawn connector (`style: line`) has a `width` (an absolute
  length from 0.1 to 5 points, 0.5 by default) and a `length` (an absolute length from 1 to 100 points, one em of the
  entry by default), a `color`, and `levels`, and no glyph; a glyph with the style line, and a width or length with the
  style glyph, are errors (`PM0012`).
- **Corner.** For the first line of each entry of a connected level the corner is two filled rectangles: a tick of the
  length and the width that starts at the left edge of the entry (the indent of its level), 0.26 em above the baseline
  of the line, and a stem of the same width and left edge that runs from the lower edge of the row above the entry (over
  the space between the two rows) down to the lower edge of the tick. At the top of a page the stem starts at the top of
  the row. The number and the title start after the length; the wrapped lines of a title hang as before and have no
  stem. The rectangles are artifacts, so the entry stays one link and one structure element.
- **Leader.** `navigation.toc.leader` is one printable character (exactly one Unicode character that is not a control or
  format character, not white space, and not unassigned or private use; a space for none) or a map with a `glyph` and a
  `spacing` (an absolute length from 0 to 50 points; `%` and `em` are errors). Without a spacing the leader is the
  character and a space, as before. With a spacing the leader glyphs (the dot, or any other glyph that the theme
  states) stand one pitch apart, the pitch being the larger of the spacing and the advance of the glyph, so that glyphs
  never overlap and a spacing of 0 is the tightest solid leader. The run of glyphs ends one page gap before the widest
  label on every entry of every page, on the last line of an entry whose title wraps (the lines before it have neither
  leader nor label), and a glyph that the fonts cannot show is replaced and reported like any other text.

The layout of the entries that applies the contracts is in the *BlockLayouter Design* (the table of contents, number
columns, connector, leader, and hanging lines) and the *Paginator Design* (the stem across the space between rows),
the binding in the *ThemeBinder Design*, and the contents style that carries the values in the *Theme Design*.

The destination name of a heading is the prefix of its file (`s1`, `s2`, and so on, the position of the file in the
document) joined with its anchor by a number sign, so that names are unique in the document and the output does not
depend on how the files are named. Destinations of captions are named by kind and number (`pm:table-1`,
`pm:figure-1`).

### Design

The subsystem keeps the naming rules in two small pure units and leaves the placement to the stages that know geometry,
so that no stage needs to know how another one names things.

Anchors follow the GitHub rules so that a link that works in the repository viewer works in the PDF file. The text of a
heading is walked by Unicode scalar value, not by UTF-16 code unit, so a letter, digit, or mark outside the Basic
Multilingual Plane (and an enclosing mark) is kept whole, and a character that is not kept is dropped whole. The
automatic anchor of a heading is numbered for repeats within its file whether or not another heading has a custom
identifier, so that adding an identifier somewhere does not renumber the other headings. A custom identifier is
reserved in the file: an automatic anchor that would equal an identifier of the file, and an identifier that an earlier
heading already owns, give a numbered anchor that no other heading has, so that no two headings share an anchor or a
destination. A link may use the exact anchor, the automatic anchor of a heading that has a custom identifier, or the
anchor in another case.

Links are resolved against the input files, not against the file system. A file is an input when its real path (through
the file scope) or, without a scope, its normalized name matches an input; paths are compared by the path identity rule
of the operating system (ignoring case on Windows and macOS, exactly on Linux), the same rule as the file scope. A link
to an input becomes a jump to a destination; a link to a file that is not an input becomes a web address under the
base address when there is one, or is reported and written as text otherwise. The path is expressed relative to the root
folder and resolved as an RFC 3986 relative reference against the base address, so a file outside the root folder (for
example `../other/README.md` from the project folder) steps up from the base address with `..`, whether or not the file
exists; no file is opened for it. A link is reported only when no address can be made for it: the target of the
project folder itself, or a root folder above the base folder of the scope. The report asks for a base address
only when none is set.
The path and the root folder are normalized before they are compared, so that a project file given as
`./printmark.yaml` (a root folder with a dot segment) gives the same addresses as one given without it; the segments of
the path and the fragment of the link are each encoded as URI components, so that a space, a number sign, or a
non-ASCII letter cannot change the meaning of the address; and a base address with a query or a fragment is not a usable
base address (a path appended after a query would be malformed), so it is refused when the project is read and gives no
address when it is used.

A link whose anchor or file heading cannot be found is reported with the code PM0028 as a warning, and its text is kept.
Strict mode (`--strict`) makes the findings about unresolved links errors: PM0028 for an anchor or file heading that is
not found, and PM0006 for a link to a file outside the document that cannot get an address, also in plain Markdown files
compiled without a project. It does not change what the layout stage reports, except that a picture or a page-layer
image that is missing or cannot be read (PM0024, PM0025, PM0019) is an error too (for example PM0029, a table of
contents that does not settle, stays a warning); the usage text of the tool says exactly this.

The table of contents and the lists are generated parts: their entries are links to destinations, and their page
labels come from a layout pass in which the generated pages are already counted. Because the table changes the pages of
what it lists, the paginator lays the document out again with the labels of the previous pass until the printed labels
equal the real ones, up to a limit of passes; a document that does not settle gets the labels of the last pass and a
warning with the code PM0029. A table of contents without page labels needs no settling for its text, but is laid out
the same way, so the same pages and destinations result. The headings of a part that stays out of the contents are not
among the destinations that the table lists, while the lists of figures and tables still list the captions of that part.

The two units do not call each other. Both are pure after construction, so the subsystem needs no state of its own
beyond the tables and targets that the parser creates for one compilation, no initialization, and no disposal.
