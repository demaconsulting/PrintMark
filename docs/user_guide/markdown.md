# Writing Markdown

PrintMark parses CommonMark with strikethrough, superscript and subscript, autolinks, pipe tables, grid tables,
definition lists, task lists, footnotes, fenced divs, TeX math, and a YAML front matter block. This chapter lists what
is rendered and how, and the small extensions for figures, diagrams, code blocks, and notes. Anything else falls back to
readable text and is reported with a diagnostic, so a build never fails because of the content of a Markdown file.
Markdown files are read as UTF-8 (a byte order mark is fine; UTF-16 and UTF-32 files with one are converted). A file
that is not valid UTF-8, has a NUL or control character, or mixes encodings is reported as `PM0055` at its line and byte
offset, see *Diagnostics*.

## Supported Constructs

| Markdown | Rendering |
| ------------------------------------- | ------------------------------------------------------------------------ |
| Headings, `#` to `######` or underlined | The styles `h1` to `h6` of the theme; optional section numbers |
| Paragraphs | Wrapped at spaces and after hyphens; justified when the theme or `--justify` asks |
| Emphasis and strong emphasis | The italic and bold faces of the font |
| Strikethrough, `~~text~~` | A line through the text |
| Superscript `x^2^` and subscript `H~2~O` | Smaller text above or below the line, see *Lists and Scripts* |
| `[^label]` and `^[text]` | A numbered note at the bottom of the page, see *Footnotes* |
| `@fig:id`, `[@tbl:a; @tbl:b]` | A linked reference such as "Figure 3", see *Cross-References* |
| `$x^2$` and `$$...$$` | An inline or a display equation drawn as vector graphics, see *Math* |
| Code spans | The fixed-pitch font of the `code` style, slightly smaller than the text |
| `[text]` followed by `{.class}` | A span: the text in a character style of the theme, see *Character Styles* |
| Hard and soft line breaks | A hard break starts a new line; a soft break is a space |
| Bulleted and numbered lists | Nested to 64 levels, with a marker for every item; a numbered list may start anywhere |
| Task lists, `- [ ]` and `- [x]` | A box in place of the bullet, see *Lists and Scripts* |
| Definition lists, `Term` and `: text` | The term in bold, the definitions indented, see *Lists and Scripts* |
| `(a)`, `a)`, `iv.`, `(1)`, `#.` lists | A list with the markers of its style, see *Pandoc Syntax* |
| Block quotations | Indented with a bar, and may contain other blocks |
| Fenced and indented code blocks | Fixed-pitch on a shaded panel, with color for a few languages |
| Horizontal rules | A line across the text width |
| `\newpage`, `<pagebreak/>` | A page break, see *Pandoc Syntax* |
| Lines that start with `\| ` | A line block: the lines keep their breaks, see *Pandoc Syntax* |
| Pipe tables and grid tables | A real table, with a themed header, stripes, borders, and a caption |
| Simple, headerless, and multiline tables | A real table as well, see *Pandoc Syntax* |
| An image alone in a paragraph | A figure with a caption, see *Figures* |
| An image inside a sentence | A picture drawn on the line, see *Pictures Inside a Sentence* |
| A fenced `mermaid`, `plantuml`, `vega-lite`, or `mathml` block | A drawn diagram or equation, see *Diagrams* |
| A fenced div, `::: warning` | An admonition box, see *Admonitions* |
| Links, autolinks, and bare addresses | Clickable links in the link color, see *Links, Contents, and Bookmarks* |

Pagination keeps each heading on the same page as the text after it, and never leaves a single line of a paragraph alone
at the top or the bottom of a page; the theme sets the number of widow and orphan lines. A document with no content is
compiled into one blank page, and a note says so (`PM0009`).

Tabs in code blocks are expanded to four-column tab stops, trailing blank lines at the end of a block are dropped, and
every other space and blank line is kept as written. Words in code are never moved from one line to the next; a line
that is wider than the panel wraps under its own indentation, or shrinks, see *Code Blocks*.

## Lists and Scripts

Three Pandoc extensions go beyond the basic list.

A **definition list** is a term on a line of its own with its definitions under it, each starting with a colon and a
space (a `~` works too). The term is set in bold and the definitions are indented under it, so a glossary needs no
table:

```markdown
PDF/UA
: The accessibility standard for PDF files (ISO 14289).

Tagged PDF
: A PDF file whose content has a logical structure.
: A requirement of PDF/UA.
```

A term may have several definitions, several lines of terms may share the definitions under them, and a definition may
hold several paragraphs, lists, or code when they are indented under it. A blank line may separate the term from its
first definition. In the structure of the PDF file a definition list is a list: the term is the label of its first item
and each definition is the body of an item. The theme styles it under `styles.definitions`, see *Themes*.

The colon that starts a definition also starts the caption of a table (`: Caption {#tbl:id}`, see *Tables*). A colon
line is the caption of a table when a table is next to it: directly below a pipe table with a blank line between them,
or above a pipe or grid table when a blank line comes before it and the table directly after the blank lines that
follow it. A colon line directly under a line of text is a definition of that text, also when a table follows it.

A **task list** is a list whose items start with `[ ]` or `[x]`. The item shows a box (☐ or ☑) in place of its bullet or
number, drawn with the fallback fonts so that it appears in any theme font; a list may mix tasks and ordinary items.
The boxes and their color are the `task-unchecked`, `task-checked`, and `task-color` keys of the `list` style.

**Superscript and subscript** are written `x^2^` and `H~2~O`. The text is set smaller (0.7 of the size around it),
raised or lowered from the line, without changing the height of the line, the words that a search or a screen reader
finds, or the structure. White space is not allowed between the markers: to put a space in, escape it with a backslash
(`P~a\ cat~`), which makes it a no-break space, and a pair of markers around text that has a blank is written as typed.
The size, the rise, and the drop are the `script-scale`, `superscript-rise`, and `subscript-drop` keys of `typography`.
The HTML tags `<sup>7</sup>` and `<sub>2</sub>` draw exactly the same way (`10<sup>7</sup>`, `H<sub>2</sub>O`), also in
table cells, headings, link text, and emphasis, with nested content kept and no diagnostic; white space inside the tags
is allowed, because they leave no doubt where the script ends.

Strikethrough is written with two tildes (`~~old~~`) and is unchanged. A single tilde is a subscript, as in Pandoc, so a
document that used `~old~` for strikethrough must change it to `~~old~~`.

## Footnotes

A footnote is a number in the text and a note at the bottom of the page that holds the number, above a short rule.
Write the number as `[^label]` and the note as a definition, anywhere in the same file:

```markdown
The unit passed the test.[^test] It was then shipped.^[By road, in one lot.]

[^test]: The test ran for 48 hours at 60 °C.

    The log is kept with the report.
```

The text that is indented four spaces under a definition is more paragraphs, lists, quotations, or code of the same
note. `^[text]` is an inline note: the text between the brackets is the note. A reference works in paragraphs, headings,
lists, quotations, admonitions, table cells, and captions. Each reference is a note of its own, so a definition that is
used twice gives two notes, and a definition belongs to the file in which it is written (a file cannot use the notes of
another one). Two references side by side (`[^a][^b]`) are two notes.

The notes are numbered in the order of their references, through the whole document, or again from 1 in every part when
the theme says `footnotes: {numbering: part}`. The number in the text links to its note and the number in front of the
note links back, and both are drawn in the styles of the `footnotes` section of the theme, see *Themes*.

Pagination reserves the room of the notes while it fills a page. A line near the bottom of a page whose note does not
fit moves to the next page together with its reference, as the rules for widows and orphans allow. A note that cannot be
placed even at the top of a page (the first line of a page cannot move) is split between lines, with at least the orphan
lines on the page and the widow lines on the next, and the rest is the first note on the next page, which has no label.
The notes of one page take at most `footnotes.max-height` of the content area (two fifths by default), so a page always
has room for text, and a document that ends with a long note gets pages that hold only the end of it.

In the tagged structure of the file each note is a `Note` element with its label (a link back to the reference) and its
paragraphs, and each number in the text is a `Reference` element that holds a link. A footnote that cannot be placed is
reported as `PM0005`: a note inside a note, a definition that no reference uses, and a heading, table, figure, or box
inside a note.

## Cross-References

A cross-reference is written where a number is needed and printed as linked text such as "Figure 3": the word comes from
the theme and the number from the caption or the heading, so the reference never disagrees with the caption, the lists
of figures and tables, or the section numbers (an appendix prints "Appendix A" or "Section A.1"). The syntax is that of
pandoc-crossref. A target carries a label, `{#prefix:name}`:

| Prefix | Target | Where the label goes |
| ------ | ------ | -------------------- |
| `fig:` | A figure | In the attributes after the image or diagram: `![Boot sequence](boot.png){#fig:boot width=50%}` |
| `tbl:` | A table | At the end of its caption: `Table: Timing values {#tbl:timing}` |
| `lst:` | A code listing | In the attributes of the fence with a `caption`: `{#lst:main caption="Main loop"}` |
| `sec:` | A section or appendix | At the end of the heading: `## Design {#sec:design}` |
| `eq:` | An equation | After a display equation: `$$E = mc^2$$ {#eq:energy}`, see *Math* |

| Written | Printed |
| ------- | ------- |
| `@fig:boot` | Figure 3 |
| `@Fig:boot` | The prefix with a capital letter on each word (for a theme that writes "figure") |
| `[@fig:a; @fig:b]` | Figures 1, 2 (three or more consecutive numbers collapse to a range, "Figures 1-3") |
| `[@fig:a; @tbl:b]` | Figure 1, Table 2 |
| `[-@fig:boot]` | 3, without the word |
| `[Panel @fig:boot]` | Panel 3, with a word of your own |
| `[@fig:boot, page]` | Figure 3 on page 7 (PrintMark's own form; pandoc-crossref has none) |

A name ends at its last letter, digit, or underscore, so `see @fig:boot.` ends the sentence normally. A reference may
come before its target. Only the five prefixes make a reference: an e-mail address, a lone `@`, `@name`, a citation such
as `[@smith2020]`, a reference in a code span, a link, and a footnote reference stay as written (a reference inside the
text of a link is the typed text). The words, the delimiters, the page wording, and the look are the `cross-references`
section of the theme, see *Themes*.

An unknown label is reported as `PM0039` and printed as "Figure ??"; a label that two targets have is `PM0040` (the
references go to the first); a target without a number (headings that are not numbered, or a caption that is not
numbered) is `PM0041` and the reference prints its title. All three are warnings, and errors in a strict build, so a
document with a broken reference is not published. In the tagged structure each reference is a `Reference` element that
holds a link.

An equation reference prints "Equation 1" (a group prints "Equations 1, 2"), and the number is the one that stands in
brackets beside the equation, see *Math*. With `canvasnet-math: false` no equation is numbered, so an `@eq:` reference
has no target and is `PM0039`.

## Math

Text between dollar signs is TeX math, with the rules of Pandoc (`tex_math_dollars`), and is drawn as vector graphics
with real text in the bundled math font, never as a picture:

```markdown
The elapsed time $T$ is the sum of the stage times $t_i$, so $T = \sum_{i=1}^{n} t_i$.

$$E[T] = \frac{1}{1-p} \sum_{i=1}^{n} t_i$$ {#eq:expected}

As @eq:expected shows, a failed run makes the build longer.
```

The rules that decide whether a dollar sign starts math:

- `$...$` is an inline equation. The opening `$` must have a character that is not a space directly to its right, the
  closing `$` must have one directly to its left, and the closing `$` must not be followed by a digit. The first `$`
  after the opening one decides: when it does not qualify, there is no math. So `costs $5 and $6` and
  `$20,000 and $30,000` stay text, and `$a_b*c$` is math, not emphasis.
- `$$...$$` is a display equation. It has no space rules, must not be empty, and may run over several lines of one
  paragraph. It stands on a row of its own, centered, and a paragraph around it is split before and after it.
- A backslash inside math escapes the next character, so `\$` inside an equation is a dollar sign that belongs to the
  equation. Outside math, `\$` is a literal dollar sign, which is how to write one where it would start math.
- A dollar sign that has no partner is text. In a code span or a code block a dollar sign is never math.

A display equation followed by `{#eq:name}` (blanks are allowed before the brace; the braces hold only the label) is
numbered: the number, such as "(1)", stands at the right edge on the baseline of the equation, and `@eq:name` refers to
it, see *Cross-References*. Only labeled display equations are counted; an unlabeled one has no number, and other
attributes in the braces stay text. A label used twice is `PM0040`.

An inline equation is a word of the line. It stands on the baseline of the text, and a line that holds a tall equation
(a fraction, a sum with limits) becomes higher, so lines without math are unchanged. An equation that is wider than the
line, or than the room beside the number of a display equation, is scaled down to fit.

Math is drawn wherever PrintMark lays text out: a paragraph, list items (ordered, bulleted, task, and nested), block
quotations, admonitions, footnotes, emphasis and strong text, headings, table cells (pipe, grid, and multi-line tables),
the captions of tables and figures, the terms and definitions of definition lists, the text of a link, and the entries
of the table of contents and of the lists of figures and tables. An equation takes the size and the color of the text
around it: the math of a heading is as large as the heading, and the math of a table cell as large as the table text. A
heading with math wraps and keeps with the next block as any heading does, and a table row that holds a tall equation
grows to hold it, with the text of the other cells of the row on the same baseline; the width of an equation counts when
the columns are sized, and an equation that is wider than its cell is scaled to it. A `$$...$$` equation that cannot be
a block of its own (it is in a heading, a table cell, or a caption) is set as inline math in the text around it. The
equation in the text of a link is part of the link, and the whole link text, the equation too, is clickable.

Some places hold characters and not pictures: the bookmarks (the outline), the title of the document, the running header
and footer, the alternative text of a figure, the anchor of a heading, and the title of a cross-reference label. In them
the TeX is written as typed, with its dollar signs, as Pandoc writes math into plain text, and nothing is reported. The
title of a document that is taken from a heading with math, such as `# The $x^2$ law`, is `The $x^2$ law`.

An equation that cannot be drawn is written as typed, with its dollar signs, in every place, and `PM0045` reports it: a
syntax error, a TeX command or environment that is not supported (the message names it and its column), a character that
no bundled font has, or an equation that is too large or too complex (more than 20,000 characters of TeX). A numbered
equation that is shown as its source keeps its number. `PM0045` is a warning, and an error in a strict build.

To turn math off, set the metadata key `canvasnet-math` to `false` (also `no` or `off`) in the front matter, in the
`metadata` of a project, or with `--meta canvasnet-math=false`. Dollar signs are then plain text in every place and
nothing is reported, which suits a document that is full of dollar amounts.

In the tagged structure an inline equation is a `Formula` element inside the element of its text (the paragraph, the
heading, the table cell, the caption, the label of the term, or the link), and a display equation is a paragraph that
holds a `Formula` and the text of its number. The TeX is the alternative text and the replacement text of the
`Formula`, so a screen reader reads it and copied text carries it. The output is accepted at every PDF/A-3 level and by
the PDF/UA checks, and is the same for the same input.

## What Is Not Rendered

HTML and some uncommon constructs fall back to text, with a diagnostic for each:

| Markdown | Fallback | Code |
| ----------------------------------- | ------------------------------------------------------------- | -------- |
| HTML blocks | Only the text content is written | `PM0003` |
| Inline HTML | Known tag dropped, text kept; unknown tag as typed; `<wbr>` is a break hint | `PM0004` |
| A footnote that cannot be placed | A note inside a note is written as text; see *Footnotes* | `PM0005` |
| An image in running text | The alternative text is written; put the image on a line of its own | `PM0002` |
| Footnotes | The label is written in square brackets, the definition as a paragraph | `PM0005` |
| An image in a cell, heading, caption, or link | The alternative text is written; the image is not drawn | `PM0002` |
| A remote image (`https:`) | The alternative text is written; PrintMark never fetches anything | `PM0002` |
| Other links (outside, no `link-base-url`) | The link text is written without a link | `PM0006` |
| A construct that the parser does not know | Its text is kept when it has any | `PM0007` |
| An equation that cannot be drawn | The TeX source is written, in any place | `PM0045` |

A comment in HTML (`<!-- ... -->`) is dropped silently, because it is invisible by definition. In running text the tag
of a known HTML element (`<span>`, `<u>`, and the like) is dropped and its text kept. `<br>` is a line break, also in a
table cell, and the tags of bold (`<b>`, `<strong>`), italic (`<i>`, `<em>`), strikethrough (`<s>`, `<del>`,
`<strike>`), superscript (`<sup>`), subscript (`<sub>`), and code (`<code>`, `<kbd>`) apply that style. `<sup>`,
`<sub>`, `<del>`, `<s>`, and `<strike>` are not reported when their tags pair; a tag of them without its partner is
dropped and reported with `PM0004`. A tag of any other name, such as `<file>` or `<path>` written as a placeholder, is
written as typed, so it stays visible.

A square bracket that does not start a link is an ordinary character, as in CommonMark and Pandoc: interval notation
such as `[0, 360)` or `[10, 20)` is printed as typed, also in a paragraph that holds a real link, and is not reported.

## Headings

Heading levels 1 to 6 take the styles `h1` to `h6`. The tags of the PDF file never skip a level and always start at
level 1, whatever the Markdown does: a file that starts with `##`, or goes from `#` to `###`, still gets a valid heading
structure, while the visual size follows the level that is written. Every heading is a destination that links, the
table of contents, and the bookmarks of the PDF file use.

A heading may end with a custom identifier in braces. The identifier is not part of the printed text:

```markdown
## Release Checklist {#checklist}
```

Pandoc attributes may also carry classes: `# Calibration limits {.appendix}` (or `{#sec:limits .appendix}`) on a level-1
heading starts the lettered appendices, A, B, C with sections A.1, see *Links, Contents, and Bookmarks*. The class is
not printed and is not part of the anchor, and on a heading below level 1 it has no effect (`PM0042`).
A heading may also end with attributes in the Pandoc style, which are not printed either: `{-}` or `{.unnumbered}`
leaves the heading out of the section numbers, and `{.unlisted}` leaves it out of the table of contents (it stays in the
bookmarks); see *Pandoc Syntax*.

Section numbers are off unless the project or the command line turns them on, see *Project Files*. A part with
`numbered: false` leaves its headings unnumbered.

## Tables

A pipe table or a grid table becomes a table (the simple, headerless, and multiline tables of Pandoc do as well, see
*Pandoc Syntax*). The first row is the header, and the colons in the separator row align the columns:

```markdown
| Step      | Time  | Note              |
| :-------- | ----: | :---------------: |
| Reset     | 1 ms  | Hardware          |
| Watchdog  | 2 ms  | Starts first      |

Table: Boot timing
```

A paragraph that starts with `Table:` or with a colon and a space, directly above or below a table, is its caption. The
caption is numbered ("Table 1: Boot timing") in the order of the document, and the table is listed in a list of tables.
A trailing `{#tbl:id}` in a caption is removed. The theme decides the colors, borders, padding, stripes, and whether the
caption goes above or below, see *Themes*. A colon line is a caption only next to a table (below a pipe table, or above
a pipe or grid table, with a blank line before it); under a line of text it is a definition, see *Lists and Scripts*.

Column widths follow the content, as in an automatic table of CSS: a column is at least as wide as its longest
unbreakable word (a word of up to 70 characters is kept whole while the table has the room) and at most as wide as its
text on one line. A table whose columns all fit on a line uses those widths; otherwise every column starts at its
narrowest width and the room that is left goes to the columns that wrap most, so a short column of numbers stays narrow
and a column of prose or test names gets the free width. The `width` key of the table style decides whether a table
always fills the content width (`full`, the default), is only as wide as its content needs (`auto`), or is a share of
the content width (`80%`, any percentage above 0 and up to 100; `100%` is the same as `full`), see *Themes* for the
table style. The separator row of a pipe table gives the widths only on purpose, as in Pandoc: when the longest source
line of a table is more than 72 characters and the dashes of the separator row differ (`|----|------------|---|`), the
widths follow the number of dashes. A separator row whose cells all have the same number of dashes (`| --- | --- |`,
`|------|------|`), or no more than three dashes each (`|-|--|---|`), carries no ratio and the content decides. A column
is never given less than its longest word by the dashes while the table has room; when the dashes would break whole
words that the content layout can keep without breaking between characters, the dashes are dropped for that table, and
so they are when they give a column less than its words and the content layout saves a line (an identifier column of 7 %
of the width, broken into eight lines); a ratio that costs no line is kept. The header row repeats on every page that
continues a table, unless the theme turns that off. Cells hold inline text. A cell that spans columns works in a grid
table. A row span is not supported, and a list or a code block in a cell is written as plain text, both with a note
(`PM0001`). A word that is wider than its column (a test name, a namespace, a path, an id) goes down a fixed ladder,
each word only as far as it needs: it keeps its spaces, then breaks after `_`, `.`, `/`, `\`, `-`, or `:` and at a
camelCase boundary (never between a hyphen and the digit after it), then, only when the table is still too narrow, a
short id such as `SYS_REQ-001` breaks at all its natural points (every one of `_ . / \ - :` and camelCase boundaries,
also a hyphen before a digit), and last a piece that is still too wide breaks anywhere. No hyphen is drawn, and copying
or extracting the text gives the word back whole. A short word of 20 characters or fewer, such as the requirement id
`REQ-001` or `SYS_REQ-001`, is not broken at any separator while the table allows it: the column is at least as wide as
the whole id wherever the table has room, even when the dashes of the separator row give the column less, and the
columns of long words give up their width first. The whole words are kept only while that costs no line: when the table
fits with whole words but wraps, and breaking the ids at their natural points (never between characters) would make the
tallest cell at least one line shorter (estimated as the widest width of a column over its width), the table takes the
narrower ids, so a long id column does not leave the title column a third of the page. A word of more than 70 characters
does not ask the table for its whole width: it needs only its widest piece between natural points, so one very long name
does not break the ids in the other columns. The column widths take the breaks of long words into account, so one column
that holds a very long word (a hash) does not break the ids in the other columns. The ladder is strict: a word breaks at
its spaces first, then at the break hints that you wrote (`<wbr>`, a zero-width space, `&shy;`, see *Break Hints*), then
at the natural points of a long word, then at all natural points of a short id, and last between characters. When the
table is too narrow for the whole words, the columns give up width rung by rung, and when even that is not enough for
one character per line the widest columns are cut first (a column whose words still fit is not cut because another
column holds a hash). When words must be broken between characters the table is reported (`PM0027`, a warning); when the
table has so many columns that not even one character per line fits in each, the text of the table is made smaller until
it fits and `PM0027` says so (use a landscape part or fewer columns). The `break-tokens` key of the table style decides
what a long word does: `true` (the default) keeps a word whole while it fits a line and uses the ladder when it does
not; `false` skips the natural points and the ids' points (a word that is too wide for its column breaks between
characters, so text never overflows) but keeps the standard Unicode (UAX #14) wrapping after a hyphen: a hyphenated word
of more than 20 characters wraps after each of its hyphens, as ordinary text does, never before a digit. The setting
switches off the extra rules of PrintMark, not the standard line breaking.

## Figures

A paragraph that holds one image, and nothing else but attributes in braces, is a figure. The alternative text is the
caption, in the Pandoc way. The picture sits in the figure style of the theme, which centers it and puts a numbered
caption below it ("Figure 1: ..."):

```markdown
![Architecture of PrintMark](architecture.svg){width=60%}
```

| Attribute | Meaning |
| ------------------- | --------------------------------------------------------------------------------- |
| `width=60%` | The width: a percentage of the content width, a length (`3in`, `80mm`, `200pt`), or pixels |
| `height=2in` | The height, in the same units; a percentage is of the content height |
| `alt="text"` | The alternative text for assistive technology, when it should differ from the caption |

A pixel is 0.75 point, so a bare number or a number with `px` is read at 96 pixels per inch. A picture is placed at its
natural size, or at the size that the attributes ask for, never wider than the content and never taller than the
`max-height` of the figure style (80% of the content height by default), and its proportions are kept. The natural size
of an SVG is its `width` and `height` when the root declares both in absolute units (a number, `px`, `pt`, `pc`, `mm`,
`cm`, or `in`) with other proportions than its `viewBox`, and otherwise the size of its `viewBox`. An image with
neither alternative text nor a title is decoration: it is drawn but not tagged. Images are looked for next to the
Markdown file that holds them, then in the `resource-path` folders, then as written, see *Paths and File Access*.

These kinds of image are read: PNG, JPEG, GIF, BMP, TIFF, JPEG 2000, SVG, the diagram sources Mermaid (`.mmd`), PlantUML
(`.puml`), and Vega-Lite (`.vl.json`), MathML equations (`.mml`), and the pages of PDF, PowerPoint, and Visio files and
OpenSCAD models, see *Pages, Slides, Models, and Equations* below. A PNG or JPEG file that the PDF library can embed
goes into the PDF file unchanged. The other raster pictures (PNG files with an alpha channel or interlacing, GIF, BMP,
and TIFF) are decoded to pixels by CanvasNet. SVG pictures, equations, and diagrams are written as vector graphics where
they can be, see *Vector Graphics or Pixels* below. A picture that is not found (`PM0024`) or cannot be read
(`PM0025`) is replaced by a line such as `[Image: Architecture of PrintMark]` and a warning. In a strict build the
warning is an error, so the document is not published with a missing figure.

### Pages, Slides, Models, and Equations

PrintMark draws every kind of file that CanvasNet draws. A PDF file, a PowerPoint presentation, a Visio drawing, and an
OpenSCAD model are pictures with more than one view, so the address ends in a fragment that chooses it:

```markdown
![The pins, page 2 of the data sheet](spec.pdf#page=2){width=70%}

![The boot sequence](boot.vsdx#page=3)

![The kickoff slide](kickoff.pptx#slide=4)

![The bracket from the front](bracket.scad#view=front&azimuth=30)
```

| File | What it shows | Fragment parameters | Written as |
| ---- | ------------- | ------------------- | ---------- |
| `.pdf` | a page (the first without a fragment) | `page=N` | pixels |
| `.pptx` | a slide | `slide=N` | pixels |
| `.vsdx`, `.vsdm` | a page of a Visio drawing | `page=N` | pixels |
| `.scad` | an OpenSCAD model | `view=`, `azimuth=`, `elevation=`, `projection=` | pixels |
| `.mml` | a MathML equation | `display=inline` or `block` | vectors |
| `.mmd`, `.puml`, `.vl.json`, `.svg` | a diagram, a chart, or a drawing | `theme=`, `param.NAME=` | vectors |

The fragment is the text after the first `#` of the address, as in an SVG link; several parameters are joined by `&`.
The `view=` of a model is `iso`, `front`, `back`, `left`, `right`, `top`, or `bottom`, and `def.NAME=` sets a model
variable. The file is looked for without the fragment, so a `#` in a file name is written `%23`. The same parameters may
instead follow the image in braces, as the Pandoc filter of CanvasNet writes them: `![Page](spec.pdf){page=2}`, with
`define-NAME=value` for a model variable and `param-NAME=value` for a chart parameter. Both forms may be used together,
and then the fragment of the address wins over an attribute of the same name. The attributes `width`, `height`, and
`alt` work as for any figure.

A fenced `openscad` block with the class `draw` draws a model written in the Markdown, with the same parameters:

````markdown
```{.openscad .draw view=top caption="The base plate"}
cube([30, 12, 4]);
```
````

Without `draw` the block stays highlighted code, as models are common in documentation. A parameter that the kind does
not use (`#page=1&bogus=2`) is reported as `PM0044` and ignored; a page, slide, or view that does not exist, and a value
that cannot be used, is `PM0025`, and the figure is replaced by a line that names the image.

A page, a slide, a Visio page, and a model are pixels by nature: they are drawn at the resolution that fits the size
they are placed at, and nothing is lost, so they are never reported as `PM0038`. A PDF page is not embedded as a
vector graphic yet.

### Picture Options

The attributes `theme`, `scale`, `size`, `background`, `dpi`, `param-NAME`, `define-NAME`, and `display` choose how
CanvasNet draws a picture, in addition to the `page`, `slide`, and `view` parameters above. They follow the image in
braces, or follow the language of a diagram fence, and the same names work as parameters of the fragment of the address
(`![Dark](flow.mmd#theme=dark)`, `![One bar](bars.vl.json#param.cutoff=4)`):

```markdown
![Both bars](bars.vl.json)

![Bars above four](bars.vl.json){param-cutoff=4}

![The flow in the dark theme](flow.mmd){theme=dark}

![The flow at half size](flow.mmd){scale=0.5}

![The flow in a 400 by 200 box on a tint](flow.mmd){size=400x200 background=#fff4d6}
```

| Option | Meaning |
| ------ | ------- |
| `theme=NAME` | The theme of a Mermaid diagram: `default`, `base`, `dark`, `forest`, or `neutral` |
| `param-NAME=VALUE` | Sets the parameter `NAME` of a Vega-Lite chart (`param.NAME` in a fragment) |
| `define-NAME=VALUE` | Sets the variable `NAME` of an OpenSCAD model (`def.NAME` in a fragment) |
| `display=block` | Draws an equation as a display (`inline` for a line of text) |
| `scale=0.5` | The natural size times a factor, from 0.001 to 8192, for every kind of picture |
| `size=400x200` | The natural size in pixels, for every kind: the picture is fitted into that box, centered |
| `background=#fff4d6` | A CSS color painted behind the picture (`transparent` for none) |
| `dpi=150` | The resolution of the pixels of a PDF page, a slide, or a Visio page, from 36 to 1200 |

`dpi` sets how many pixels per inch a page is drawn with, in place of the `dpi` of the figure style (300 by default); it
never changes the size the picture is placed at (use `width=` for that), only how sharp it is. A page that is
`![Page](report.pdf){page=1 dpi=96 width=50%}` is drawn at 96 pixels per inch, which makes a smaller file than the
default. A `dpi` that is not a number from 36 to 1200, or that follows a picture that has no pixels of its own to set
(an SVG file, a diagram, a PNG file), is `PM0044` and the figure style is used.

`scale` and `size` change the natural size of the picture, which the layout starts from, so a figure is placed at the
scaled size unless `width` or `height` asks for another; a picture inside a sentence, which is otherwise as high as a
line of text, keeps the size that they give. Use `size` or `scale`, not both: the two together are an error
(`PM0025`). A diagram, a chart, an equation, and an SVG file stay vector graphics at any scale. A PNG or JPEG file with
only a `scale` is still embedded as it is, and is placed at the scaled size; with a `size` or a `background` it is
drawn again into pixels. The names are not case sensitive, but the name of a model variable or chart parameter keeps
its case. Two sets of options on one file are two pictures, so a document may draw the same chart twice with different
parameters.

An option that does nothing is never silent. An attribute that is neither PrintMark's (`width`, `height`, `alt`,
`caption`, `#label`, `.class`) nor one of the options above, an option that the kind of picture does not use (`theme` on
a PDF page, `page=2` on a diagram, a chart parameter that the chart does not declare), and an option given twice with
different values are `PM0044`, a warning and an error in a strict build; the picture is still drawn. A value that cannot
be used (an unknown theme, a color that is not CSS) is `PM0025`.

### Pictures Inside a Sentence

A local image inside the text of a paragraph (also of a list item or a quotation) is drawn on the line it stands in:

```markdown
Press ![the power button](power.svg) to start, or ![](reset.png){height=10pt} to reset.
```

Without a size the picture is as high as a line of text, with its proportions kept. The attributes `width` and `height`
after the image (the same units as for a figure) set another size, and a picture is never wider than the text. The
bottom edge of the picture stands on the baseline of the line, and a line that holds a picture taller than the room
above the baseline grows upward so that it never overlaps the line above. The picture is not numbered, captioned, or
listed.

For assistive technology the picture is a figure inside its paragraph, read in the order of the sentence, with the
alternative text of the image (else its title); an image with neither is decoration. A picture that is not found
(`PM0024`), cannot be read (`PM0025`), or is drawn as pixels instead of vectors (`PM0038`) is reported as for a figure,
and its alternative text is written in its place.

An image is not drawn, and its alternative text is written with `PM0002` instead, when it is inside a table cell, a
heading, a caption, a line block, or a link, or when its address is empty or remote. `PM0002` is a warning, and an error
in a strict build, so a picture that is lost cannot pass unnoticed. The attributes after an image in a paragraph that
also holds a bracketed span are dropped.

## Diagrams

A fenced block whose language is `mermaid`, `plantuml` (or `puml`), `vega-lite` (or `vegalite`, `vl`), or `mathml` (or
`mml`, an equation) is drawn as a figure, and so is one whose language is `openscad` and that has the class `draw`. The
attributes after the language are the same as for images, with or without braces, and `caption` replaces the alternative
text as the caption:

````markdown
```mermaid {caption="Build flow" width=70%}
graph LR
  Commit --> Build --> Test --> Release
```
````

The Pandoc form, as used by the `mermaid-filter` convention, is the same diagram: the language is a class in braces, and
the label of the figure, the caption, and the size are in the braces too. `{.mermaid}`, `{.plantuml}`, `{.puml}`, and
`{.vega-lite}` all work, with or without attributes:

````markdown
```{.mermaid #fig:flow caption="Build flow" width=70% imageClass="mermaid" format=svg}
graph LR
  Commit --> Build --> Test --> Release
```
````

The attributes that only a Pandoc filter reads, `imageClass` and `format`, have no effect and
are reported as information (`PM0014`) that never fails a strict build; `theme`, `scale`, `size`, `background`, and
`param-NAME` are applied, see *Picture Options*. An attribute that nothing reads is `PM0044`. A diagram in a footnote
cannot be drawn, because a footnote holds no figure: that is `PM0026` too.

A `mathml` fence draws an equation, the same as `![An equation](x.mml)` with the MathML in the file. The `caption`,
`width`, `alt`, and `display` attributes work as above, and without `alt` the alternative text is the caption, or
"MathML equation" when there is no caption. `{.mathml}` and `{.mml}` work in the Pandoc form:

````markdown
```{.mathml caption="An equation" width=50%}
<math><mi>y</mi><mo>=</mo><mn>2</mn></math>
```
````

A diagram with an error in its source, or a chart whose data file (or a diagram whose include) is missing or refused by
the file access mode, cannot
be drawn: the source is shown as a code block instead, with a warning (`PM0026`, an error in a strict build). Notes of
the renderer that do not stop the drawing are reported as `Info` with the same code. A Vega-Lite chart may name a data
file (`"data": {"url": "data.csv"}`) next to the chart, a PlantUML diagram may include a file, and an SVG may link to
a picture; they are read through the file scope from the folder of the picture, see *Paths and File Access* for what a
picture may read.

### Vector Graphics or Pixels

Diagrams, equations, and SVG pictures are written into the PDF file as vector graphics: lines, shapes, and text instead
of a bitmap. They stay sharp at any zoom and at the resolution of the printer, they make a smaller file, and their
labels are real text that a reader can select and search and that assistive technology reads inside the figure. The
picture has the same size and place as it would have as pixels, so the pages of the document do not change.

A picture is drawn as a vector graphic only when all of it can be drawn exactly. A style sheet (`style` element with
type, class, and id selectors), clip paths, `use`, linear and radial gradients (with opacity), embedded PNG and JPEG
images, `letter-spacing` and `word-spacing`, a `font-weight` that picks the real face of the family (a number from 1 to
1000, `normal`, `bold`, `bolder`, or `lighter`: `300` is Montserrat Light; a number from 501 to 599, which drew the
Regular face before, now draws the bold face of a family that has a regular and a bold face only, such as Liberation
Sans), font sizes written as `initial`, a keyword
(`small`, `x-large`, ...), `larger`, `smaller`, an `em`, or a percentage, and a `preserveAspectRatio` of any kind
(`none` included, with the strokes distorted as a browser distorts them; an SVG whose root has an absolute `width` and
`height` of other proportions than its `viewBox` is drawn at that width and height, as a browser draws it, so
`width="300" height="100" viewBox="0 0 100 100" preserveAspectRatio="none"` is a 225 by 75 point figure with the square
stretched, unless a `size` or `scale` is given) are drawn exactly, and an SVG file that links to other files (a page of
a PDF file, a PNG) is one drawing that holds them as images. A filter on a shape, a group, text, or an image (a drop
shadow, a blur) is drawn as pixels for that element alone, clipped to its filter region, while the rest of the picture
stays vector: the file has one image for that element, and a note (`PM0026`, information, which never fails a strict
build) says so. Otherwise the whole picture is drawn as pixels, at the resolution that fits the size it is placed at on
the page (300 pixels per inch by default, at most 3600 pixels wide; see `dpi` and `max-pixel-width` of the figure style,
which apply to these pictures only), and a warning (`PM0038`) says why. The picture is complete, but a vector drawing
was lost, so a strict build fails on it. What is drawn as pixels:

- an SVG that uses a pattern, a mask, a filter that is not defined, a CSS filter function such as `blur(2px)`, a filter
  inside a `use` or a marker, or more than 16 elements with a filter;
- an SVG with an image that is a file or a web address (an image embedded as a PNG or JPEG data address is fine, and so
  is a link that CanvasNet reads for you: a composition of pictures stays one drawing), a gradient on an outline or on
  text, a repeating gradient (`spreadMethod="reflect"` or `"repeat"`), a style sheet with a combinator, a pseudo-class,
  an attribute selector, or an at-rule, a `use` of another file, a clip path with several shapes, or a line join of
  SVG 2 (`miter-clip` or `arcs`);
- a picture with text in a character that no bundled font has, for example Japanese;
- a picture with more than 200,000 drawing operations;
- a diagram that cannot be drawn as vector graphics (rare).

### Very Wide and Tall Pictures

Tools that draw architecture diagrams write SVG files that are tens of thousands of units wide (12000 by 600, 46446 by
3870). Such a picture is judged by the size it is placed at, never by its natural size, so it is not dropped or refused
for being large: `![Design](design.svg)` scales it to the width of the page, `{width=600px}` places it 600 pixels wide,
and `{width=100%}` places it at the full width, in each case with its proportions kept. When the picture can be drawn
exactly it is a vector graphic at any size. When it cannot (it is in the list above), the pixels are drawn once, at the
width it is placed at times the `dpi` of the figure style, and never at the natural size. They are also limited by
`max-pixel-width`, by 8192 pixels on a side (a very tall picture is drawn narrower), and by 16 million pixels in all. A
picture of extreme proportions, such as 1 unit across and 10000 high, is drawn one pixel across and 8192 high (a very
flat one is one pixel high) and is never dropped for its shape.
When one of these limits lowers the resolution below what `dpi` asks for, a note (`PM0026`, information) says so; a note
does not fail a strict build, but the warning `PM0038` that the picture is pixels does. Only a picture that declares
more than 8000000 units on a side is refused (`PM0025`): correct its `width`, `height`, or `viewBox`. Each figure that
has a problem is reported at its own file and line.

A PNG or JPEG file is never redrawn: it is embedded as it is. A picture that is pixels by nature (a PDF page, a slide, a
Visio page, a model, a raster file) is not on this list: no vector drawing was lost, so it is not reported.

A diagram is drawn in memory: no temporary folder and no file is made, so it is a vector graphic with
`--file-access follow` (the default), `--file-access within`, `--file-access block`, and `--allow-root` alike, and so is
an SVG file. The files that a picture names (the data file of a chart, an include, a link of an SVG) are read through
the file scope, from the folder of the picture, and a file that the mode refuses is reported (`PM0026` for a diagram,
`PM0024` for a link). See *Paths and File Access*.

## Code Blocks

A fenced or indented block is code. The language is the first word after the opening fence, or the first class of a
Pandoc attribute block (`{.cs ...}`). The attributes that follow style that one block:

````markdown
```csharp {font-size=8pt line-numbers highlight="2,4-5" wrap=false caption="A listing" start=10}
var a = 1;
return a;
```
````

| Attribute | Meaning |
| -------------------------- | ------------------------------------------------------------------------------- |
| `font-size=8pt` | The font size: 3 to 72 points; also written `fontsize` or `size`; `8` and `8pt` both work |
| `line-numbers` | Numbers the lines; also `linenumbers`, `numbers`, or the Pandoc class `.numberlines` |
| `start=10` | The number of the first line; it also turns the numbers on (`startfrom`, `first-line`) |
| `highlight="2,4-5"` | Gives these lines a colored background; also `hl_lines`, `hl-lines`, `highlight-lines` |
| `wrap=false` | Keeps every line whole by shrinking the text to fit, see below; `nowrap` does the same |
| `caption="A listing"` | A numbered caption above the block ("Listing 1: A listing") |

A bare word turns a switch on, and `=false`, `=no`, `=off`, or `=0` turns it off. Line numbers are decoration: reading
the code aloud, or extracting its text, does not include them. Without `wrap=false`, a line that is wider than the panel
wraps under its own indentation: it breaks at a space, and only a word that is wider than the panel by itself is broken
between two characters. With `wrap=false`, the text of the block is shrunk until the longest line fits, down to
6 points. When even that is too wide, the lines wrap after all and a warning says so (`PM0031`).

The built-in highlighter colors these languages, which it knows by these names (the case does not matter):

| Language | Names after the fence |
| ----------- | ----------------------------------------------------------------------------------- |
| C# | `csharp`, `cs`, `c#` |
| PowerShell | `powershell`, `ps1`, `pwsh`, `ps` |
| JSON, JSON Lines | `json`, `jsonc`, `jsonl`, `ndjson`, `jsonlines` |
| YAML | `yaml`, `yml` |
| XML | `xml`, `csproj`, `props`, `targets`, `xaml`, `html`, `xhtml`, `svg`, `slnx` |
| Shell | `bash`, `sh`, `zsh`, `shell`, `ksh`, `shellscript` |
| TOML | `toml` |
| INI | `ini`, `cfg`, `properties`, `editorconfig` |
| Markdown | `markdown`, `md`, `mdown`, `commonmark`, `gfm` |
| Python | `python`, `py`, `python3`, `py3` |
| JavaScript | `javascript`, `js`, `jsx`, `mjs`, `cjs`, `node` |
| TypeScript | `typescript`, `ts`, `tsx`, `mts`, `cts` |
| SQL | `sql`, `tsql`, `mysql`, `pgsql`, `postgresql`, `plsql`, `sqlite` |
| Dockerfile | `dockerfile`, `docker`, `containerfile` |
| diff | `diff`, `patch`, `udiff` |
| Groovy | `groovy`, `gradle`, `jenkinsfile` |
| nginx | `nginx`, `nginxconf` |
| C | `c`, `h` |
| C++ | `cpp`, `c++`, `cc`, `cxx`, `hpp`, `hh`, `hxx`, `cplusplus` |
| VHDL | `vhdl`, `vhd` |

A shell script and a TOML file, for example, are colored like this:

````markdown
```bash
#!/bin/bash
set -e
echo "hello $USER"   # greet
```

```toml
[server]
port = 8080
name = "demo"
```
````

A fence of Markdown colors the fenced code inside it by its own language, and a `diff` colors the added and the removed
lines. The names for plain text (`console`, `shell-session`, `terminal`, `text`, `txt`, `plain`, `output`, `log`) are
never colored, so a console session or a log is shown as written.

The highlighter is small and approximate on purpose: it recognizes keywords, types, strings, comments, numbers,
directives, property names, and punctuation, and nothing about grammar, so unusual code may be colored imperfectly but
is always shown exactly as written. Any other language, and a block with no language, is shown plain in the code font
with no diagnostic. Every language uses the same ten token colors of the theme (see *Themes*); there are no colors for a
single language.

### Including a File in a Code Block

A fence with `include="path"` shows the lines of a file instead of a body, so that a listing stays what the file says.
The path starts at the folder of the Markdown file, as the path of an image does, and the file is read through the same
file scope as every other file of the document: `--file-access` and `--allow-root` apply to it, and a file outside the
allowed roots is refused. The fence takes the options of any fence (`caption`, `#lst:id` for a reference,
`line-numbers`, `start`, `highlight`, `font-size`, `wrap`) and `lines`, one-based line numbers and ranges such as
`10-40,55`:

````markdown
```cs {include="src/Parser.cs" lines="10-40,55" caption="The parser" #lst:parser line-numbers}
```
````

The block is always a listing, whatever the file: the file is never read as Markdown, so a Markdown file that is
included is shown as text, and an included file cannot include another. Without a language word, the extension of the
file chooses the language. `start` and `highlight` count the lines that are shown, not the lines of the file (`start=10`
numbers the first line that is shown 10). The fence must have no body. Everything that goes wrong is a `PM0053` warning
at the line of the fence, and an error in a strict project: a body (it is ignored), a file that is missing or refused
(the block is left out), a `lines` that is not a list of ranges or that chooses no line (the whole file is shown), a
range that runs past the end of the file (it is cut there), and a language that the highlighter does not know (the lines
are shown as plain text). The included file is read as UTF-8 text like every input: one that is not valid UTF-8, or
has a NUL or control character, is a `PM0055` warning at the fence that names the included file (see *Diagnostics*).
To list a whole file as a part of the document, see *Project Files*.

## Admonitions

A fenced div makes a box with a colored bar, a title, and the blocks inside it. The first word after the colons is the
kind:

```markdown
::: warning
Do not power off the unit **during** a write.
:::

::: {.tip title="Handy"}
- One
- Two
:::
```

The kinds are `note`, `tip`, `important`, `warning`, and `caution`, and the names `info`, `hint`, `attention`, `danger`,
and `error` stand for `note`, `tip`, `important`, `caution`, and `caution`. A `title` attribute replaces the title.
The Pandoc forms `::: {.tip}` and `::: {custom-style="Warning"}` work as well. A name that no style knows gets the
colors of a note and its own name as the title, so `::: {custom-style="Very Bad"}` prints a box titled "Very Bad". A
theme adds or changes a kind under `styles.admonitions`, see *Themes*.

## Pandoc Syntax

Documents that were written for Pandoc use a few constructs that CommonMark does not have. PrintMark reads the ones
below, so such documents print as they were written, and the help card `markdown/pandoc`
(`printmark help markdown/pandoc`) has the same rules in short form.

### Ordered Lists with Letters and Roman Numerals

The marker of a numbered list may be a number, a letter, or a roman numeral, with a period, a closing parenthesis, or
parentheses around it. The automatic number `#.` counts for you:

```markdown
(a) Prepare the unit
(b) Check the cable
(c) Switch it on

iv. Fourth, because the list starts at four
v. Fifth

#. Counted automatically
#. And again
```

The first item sets the style and the start of the list (`(c)` starts at c, `iv.` at four), and the other items are
counted on from there. The markers are printed as the first item wrote them: `(a)`, `iv.`, `I.`. Past `z` the letters
go on as `aa`, `ab`, and a roman numeral above 3999 is printed with digits. A list of numbers followed by a period or a
parenthesis (`1.`, `1)`) is the ordinary Markdown list and is printed as `1.`, `2.`.

The rules of Pandoc keep ordinary text from becoming a list, and PrintMark is stricter in one place. The first item
needs a blank line before it (or the start of the file, a heading, or the list item that holds it); an uppercase letter
and a period need two spaces after them, so that `B. Russell` stays text; and a lone `i` or `I` is a roman numeral,
while any other lone letter is a letter. A marker that could start a sentence (`(a)`, `a)`, `A.`, `i.`, `(1)`, `(iv)`)
starts a list only when a second item follows it at the same indent, with the same delimiter style and the next value
(`(a)` then `(b)`, `i.` then `ii.`): a paragraph such as `(a) is a sentence.` stays text, although Pandoc itself would
make it a list. The automatic marker `#.` is never the start of a sentence and is a list on its own. Lists in block
quotations, code, and front matter are not changed.

### Heading Attributes

A heading may end with an attribute block in braces: `# Preface {-}` or `# Preface {.unnumbered}` leaves the heading
without a section number and does not advance the numbers of the other headings, and `# Notes {.unlisted}` leaves it out
of the table of contents (it stays in the bookmarks). The classes can be combined with an identifier, as in
`{#intro .unnumbered .unlisted}`. The block is never printed, and braces that are not attributes, such as `## Fill in
{Name}`, stay in the text. Any other class, and every `key=value` pair, is ignored and reported once for each name as
`PM0051`, which is information and never fails a strict build.

### Page Breaks

A paragraph that holds only `\newpage`, `\pagebreak`, `\clearpage`, `<pagebreak/>`, or `<pagebreak></pagebreak>` starts
the next block on a new page. The marker is not printed, two breaks in a row are one, and a break at the end of a part
makes no blank page. A marker inside a sentence stays text.

### Line Blocks

Lines that start with a bar and a space keep their line breaks, and the spaces after the bar keep the indent:

```markdown
| Example Corporation
|   Building 7, Room 12
| 100 Main Street
```

A line without a bar continues the line before it, a lone bar is an empty line, and emphasis, code, and links work
inside the lines.

### Simple, Headerless, and Multiline Tables

The tables that Pandoc calls simple, headerless, and multiline are real tables, not text. A simple table is a header
line over a line of dash groups, with one line for each row:

```markdown
  Name   Qty   Note
-------- ---- ------
Apples    12   red
Pears      3   green
```

Each group of dashes is a column, and the text is cut at the middle of the gaps between the groups; the last column runs
to the end of the line. The header text decides the alignment, as in Pandoc: text that is flush with both ends of the
dashes keeps the table's default, text flush left or flush right aligns that way, and text with room on both sides is
centered. The same table, as PrintMark prints it:

  Name   Qty   Note
-------- ---- ------
Apples    12   red
Pears      3   green

A headerless table has no header line. It starts with the line of dash groups and ends with a closing line of dashes,
and the first row decides the alignment. A multiline table lets a row span lines: the rows are separated by blank
lines, the lines of a cell are joined with a space (when a row has no blank line below it, a line with an empty first
column continues the row above, so the wrapped lines of a cell stay one cell), and the lengths of the dashes always
give the relative widths of the columns:

```markdown
-------------------------------
 Id   Description
---- --------------------------
 1    The first line of a
      description that goes on

 2    A short one
-------------------------------
```

The cells are Markdown, so emphasis, links, code, and `<br>` work in them, and a caption is written as for a pipe
table. A simple table takes the widths of its dashes only when one of its lines is longer than 72 characters. A table
needs a blank line before it, as in Pandoc, and a table in a list item is indented by the text of the item. A single
group of dashes under a line is a heading, and `- - -` is a horizontal rule, so neither is a table.

Text that looks like a table but fits none of the forms is never turned into a heading and never lost: it is written
as ordinary text and reported as `PM0050`, a warning that is an error in a strict build. The usual reasons are a header
with no row below it, a multiline table without its closing line of dashes, and a word that crosses the boundary of two
columns because the text is not aligned with the dashes. Align the text, complete the table, or write a pipe table.

### Spans with Attributes

A bracketed span may carry the attributes of Pandoc: `[text]{.class}` uses the first class as its character style, see
*Character Styles*. An identifier, a `key=value` pair such as `style="color:red"`, and a further class are ignored and
reported as `PM0051`, and the text of the span is printed. A list without a class, such as `[text]{style="color:red"}`,
is not a span, so the text is printed alone. Braces with no class, identifier, or pair, such as `[x]{field}`, stay text.
A theme defines the look of a class, not the document, so a color is not taken from a `style` attribute.

## Text and Fonts

The text is set in Liberation Sans at 11 points, and code in Liberation Mono, unless the theme says otherwise. The
fonts come from the DemaConsulting.Fonts packages, and PrintMark embeds the characters it uses as subsets in every PDF
file, so the output does not depend on the fonts that are installed on the machine that compiles it; fonts on the
machine are used only when you ask for them (`--system-fonts`, see *Command-Line Reference*), and then only for a
character that no bundled or theme font has. A theme can use other TrueType or CFF fonts, see *Themes*, and can name a
font for the characters that the bundled fonts lack (`typography.fallback-fonts`, see *Fallback Fonts* in *Themes*).

Every character that the font of the text lacks is drawn with the first face of a fixed fallback chain that has it:
Liberation (Sans, Serif, or Mono, as the font of the text asks), Noto Sans, Noto Sans Math, Noto Sans Symbols, Noto Sans
Symbols 2, and Noto Emoji (Montserrat, the last stage, has no character of its own to add). So the status symbols that
tools write in reports (✓ ✔ ✅ ☑ ❌ ✗ ⚠), arrows such as →, mathematical symbols, and emoji are drawn as written. The
emoji are monochrome. Only a character that no font of the chain has, such as a private-use code point or Japanese text
(unless the theme names a font for it in `typography.fallback-fonts`), is replaced by a question mark and reported once
(`PM0035`, a warning, and an error in a strict build).

The zero-width space (U+200B), `<wbr>`, and the soft hyphen (`&shy;`) tell a long word where it may break, see *Break
Hints*. Kerning is on by default, and justification is off.

### Break Hints

A long file name, an identifier, or a generated test name can say where it may break. Three hints work, in running
text, headings, table cells, and inline code, and they are tried before the automatic break points:

- `<wbr>` or the zero-width space (U+200B): an invisible place to break. Nothing is drawn, and `<wbr>` is not reported
  (no `PM0004`).
- `&shy;` or the soft hyphen (U+00AD): an optional hyphen. Nothing is drawn unless the line breaks there; then a hyphen
  is drawn at the end of the line, in the font of the text before it.

```markdown
The class `ConfigurationManager<wbr>RepositoryFactory` and the word break&shy;able can break in the middle.
```

The example is in a fenced code block, which prints everything as typed; in running text the first hint is invisible and
the second shows a hyphen only if the line ends there. Inside a backtick code span CommonMark also takes `<wbr>` and
`&shy;` literally, so they print as typed; that is how this guide can show them. To break inside inline code write the
HTML element form, `<code>ConfigurationManager<wbr>RepositoryFactory</code>` (it also takes `&shy;`), or type the
characters U+200B and U+00AD in the backticks. A fenced code block does not use hints.

The order is: spaces, then your hints, then the automatic points of long words (`_ . / \ - :` and camelCase boundaries),
then all the natural points of short ids, and last between characters. A word breaks at its hints when the pieces
between them fit a line, and the automatic points are used only inside a piece that is still too wide. In a table, a
column needs only the width of its widest piece between hints (with the hyphen for a soft hyphen). A hint at the start
or end of a word, or next to another hint, does nothing; a soft hyphen next to a zero-width space is only a zero-width
space. The text that a reader copies or a screen reader or search tool extracts is the word as you wrote it, without the
hint characters and without the hyphen that was drawn. A hint is never part of a heading anchor, a bookmark, or the
title of the document.

### Character Styles

A word, a phrase, or a placeholder can have a look of its own inside a line. Write the text in square brackets and
follow it directly with a class in braces, and the theme decides how the class looks:

```markdown
Replace [the lamp model]{.placeholder} before you start, and read the [note]{.caps} that follows.
```

The class is a letter followed by letters, digits, underscores, and hyphens, and it names a character style under
`styles.spans` of the theme, see *Themes*. The text of a span may hold emphasis, code spans, links, and other spans. A
span works in paragraphs, headings, list items, table cells, and captions, and the same notation works in the text of
headers, footers, and layers of a theme, see *Page Templates*. The markers are not part of the text: a reader, a search,
the outline, and the anchor of a heading find the words without the brackets and braces, so the heading
`# Notes [on]{.caps} spans` has the anchor `#notes-on-spans`. The look of a span may change the letters that are drawn,
though: when the class sets a `text-transform` (for example capitals), the PDF file holds the transformed letters and a
reader or a search that extracts the text from the file gets them, while the words that the anchor and the document
model hold stay as written, see *Themes*.

Text that only looks like a span stays text. A bracket without its braces, braces without a bracket, an empty pair of
brackets, a space between the bracket and the braces, a class that is not valid, and a bracket that is written with a
backslash (`\[`) are written as they are, and so are braces around a field name such as `{title}`; PrintMark does not
read Pandoc attributes on running text. A bracket that is also the label of a reference link of the document (a
definition such as `[ref]: https://example.com`) is a link, not a span: Markdown turns `[ref]` into the link first and
`{.class}` stays as text, so give the span another text or write the link in full. A class that the theme does not
define is reported once for each class
(`PM0036`, a warning) with the file and the line, and the text is written without a style.
