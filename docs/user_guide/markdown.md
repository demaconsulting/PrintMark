# Writing Markdown

PrintMark parses CommonMark with strikethrough, autolinks, pipe tables, grid tables, fenced divs, and a YAML front
matter block. This chapter lists what is rendered and how, and the small extensions for figures, diagrams, code blocks,
and notes. Anything else falls back to readable text and is reported with a diagnostic, so a build never fails because
of the content of a Markdown file.

## Supported Constructs

| Markdown | Rendering |
| ------------------------------------- | ------------------------------------------------------------------------ |
| Headings, `#` to `######` or underlined | The styles `h1` to `h6` of the theme; optional section numbers |
| Paragraphs | Wrapped at spaces and after hyphens; justified when the theme or `--justify` asks |
| Emphasis and strong emphasis | The italic and bold faces of the font |
| Strikethrough | A line through the text |
| Code spans | The fixed-pitch font of the `code` style, slightly smaller than the text |
| `[text]` followed by `{.class}` | A span: the text in a character style of the theme, see *Character Styles* |
| Hard and soft line breaks | A hard break starts a new line; a soft break is a space |
| Bulleted and numbered lists | Nested to 64 levels, with a marker for every item; a numbered list may start anywhere |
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
| A fenced `mermaid`, `plantuml`, or `vega-lite` block | A drawn diagram, see *Diagrams* |
| A fenced div, `::: warning` | An admonition box, see *Admonitions* |
| Links, autolinks, and bare addresses | Clickable links in the link color, see *Links, Contents, and Bookmarks* |

Pagination keeps each heading on the same page as the text after it, and never leaves a single line of a paragraph alone
at the top or the bottom of a page; the theme sets the number of widow and orphan lines. A document with no content is
compiled into one blank page, and a note says so (`PM0009`).

Tabs in code blocks are expanded to four-column tab stops, trailing blank lines at the end of a block are dropped, and
every other space and blank line is kept as written. Words in code are never moved from one line to the next; a line
that is wider than the panel wraps under its own indentation, or shrinks, see *Code Blocks*.

## What Is Not Rendered

HTML, footnotes, and some uncommon constructs fall back to text, with a diagnostic for each:

| Markdown | Fallback | Code |
| ----------------------------------- | ------------------------------------------------------------- | -------- |
| HTML blocks | Only the text content is written | `PM0003` |
| Inline HTML | A known tag is dropped and its text kept; an unknown tag is written as typed | `PM0004` |
| Footnotes | The label is written in square brackets, the definition as a paragraph | `PM0005` |
| An image in a cell, heading, caption, or link | The alternative text is written; the image is not drawn | `PM0002` |
| A remote image (`https:`) | The alternative text is written; PrintMark never fetches anything | `PM0002` |
| Other links (a file outside the document) | The link text is written without a link | `PM0006` |
| A construct that the parser does not know | Its text is kept when it has any | `PM0007` |

A comment in HTML (`<!-- ... -->`) is dropped silently, because it is invisible by definition. In running text the tag
of a known HTML element (`<span>`, `<sup>`, `<u>`, and the like) is dropped and its text kept. `<br>` is a line break,
also in a table cell, and the tags of bold (`<b>`, `<strong>`), italic (`<i>`, `<em>`), strikethrough (`<s>`, `<del>`),
and code (`<code>`, `<kbd>`) apply that style. A tag of any other name, such as `<file>` or `<path>` written as a
placeholder, is written as typed, so it stays visible.

## Headings

Heading levels 1 to 6 take the styles `h1` to `h6`. The tags of the PDF file never skip a level and always start at
level 1, whatever the Markdown does: a file that starts with `##`, or goes from `#` to `###`, still gets a valid heading
structure, while the visual size follows the level that is written. Every heading is a destination that links, the
table of contents, and the bookmarks of the PDF file use.

A heading may end with a custom identifier in braces. The identifier is not part of the printed text:

```markdown
## Release Checklist {#checklist}
```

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

A paragraph that starts with `Table:` or with a colon and a space, directly above or below a table, is its caption.
The caption is numbered ("Table 1: Boot timing") in the order of the document, and the table is listed in a list of
tables. A trailing `{#tbl:id}` in a caption is removed. The theme decides the colors, borders, padding, stripes, and
whether the caption goes above or below, see *Themes*.

Column widths follow the content: every column gets at least the room its longest word needs, and the rest is shared in
proportion to how much wider each column would like to be. The `width` key of the table style decides whether a table
always fills the content width (`full`, the default), is only as wide as its content needs (`auto`), or is a share of
the content width (`80%`, any percentage above 0 and up to 100; `100%` is the same as `full`), see *Themes* for the
table style. When the longest source line of a pipe table is more than 72 characters, the widths follow the number of
dashes in the separator row, as in Pandoc. Keep the source lines short, or set the dashes on purpose. The header row
repeats on every page that continues a table, unless the theme turns that off. Cells hold inline text. A cell that spans
columns works in a grid table. A row span is not supported, and a list or a code block in a cell is written as plain
text, both with a note (`PM0001`). When the columns cannot all be given the width of their longest word, the columns are
squeezed and the words that do not fit are broken between characters (`PM0027`).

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
`max-height` of the figure style (80% of the content height by default), and its proportions are kept. An image with
neither alternative text nor a title is decoration: it is drawn but not tagged. Images are looked for next to the
Markdown file that holds them, then in the `resource-path` folders, then as written, see *Paths and File Access*.

These kinds of image are read: PNG, JPEG, GIF, BMP, TIFF, SVG, and the diagram sources Mermaid (`.mmd`), PlantUML
(`.puml`), and Vega-Lite (`.vl.json`). A PNG or JPEG file that the PDF library can embed goes into the PDF file
unchanged. The other raster pictures (PNG files with an alpha channel or interlacing, GIF, BMP, and TIFF) are decoded to
pixels by CanvasNet. SVG pictures and diagrams are written as vector graphics where they can be, see *Vector Graphics
or Pixels* below. A picture that is not found (`PM0024`) or cannot be read
(`PM0025`) is replaced by a line such as `[Image: Architecture of PrintMark]` and a warning. In a strict build the
warning is an error, so the document is not published with a missing figure.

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

A fenced block whose language is `mermaid`, `plantuml` (or `puml`), or `vega-lite` (or `vegalite`, `vl`) is drawn as a
figure. The attributes after the language are the same as for images, with or without braces, and `caption` replaces the
alternative text as the caption:

````markdown
```mermaid {caption="Build flow" width=70%}
graph LR
  Commit --> Build --> Test --> Release
```
````

A diagram with an error in its source, or a chart whose data file is missing or refused by the file access mode, cannot
be drawn: the source is shown as a code block instead, with a warning (`PM0026`, an error in a strict build). Notes of
the renderer that do not stop the drawing are reported as `Info` with the same code. A Vega-Lite chart may name a data
file (`"data": {"url": "data.csv"}`) next to the chart; see *Paths and File Access* for when it is loaded.

### Vector Graphics or Pixels

Diagrams and SVG pictures are written into the PDF file as vector graphics: lines, shapes, and text instead of a
bitmap. They stay sharp at any zoom and at the resolution of the printer, they make a smaller file, and their labels
are real text that a reader can select and search and that assistive technology reads inside the figure. The picture
has the same size and place as it would have as pixels, so the pages of the document do not change.

A picture is drawn as a vector graphic only when all of it can be drawn exactly. Otherwise the whole picture is drawn
as pixels, at the resolution that fits its size on the page (300 pixels per inch by default, at most 3600 pixels wide;
see `dpi` and `max-pixel-width` of the figure style, which apply to these pictures only), and a warning (`PM0038`)
says why. The picture is complete, but a vector drawing was lost, so a strict build fails on it. What is drawn as
pixels:

- an SVG that uses a gradient, a pattern, a mask, a clip path, or a filter other than a plain background behind a label;
- an SVG with an embedded image, a style sheet (a `style` element), `use`, or a line join of SVG 2 (`miter-clip` or
  `arcs`);
- a picture with text in a character that no bundled font has, for example Japanese;
- a picture with more than 200,000 drawing operations;
- a diagram whose private temporary folder cannot be made or written (rare).

A PNG or JPEG file is never redrawn: it is embedded as it is.

To be written as vector graphics, a diagram is exported through a private temporary folder. The tool makes one for the
compile and deletes it when the diagram is done, and CanvasNet works only inside it. The folder is part of the tool, not
content of your document, so it is available in every mode: a diagram is a vector graphic with `--file-access follow`
(the default), `--file-access within`, `--file-access block`, and `--allow-root` alike, and so is an SVG file, which is
read through the scope. See *Paths and File Access*.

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

The rules of Pandoc keep ordinary text from becoming a list. The first item needs a blank line before it (or the start
of the file, a heading, or the list item that holds it); an uppercase letter and a period need two spaces after them, so
that `B. Russell` stays text; and a lone `i` or `I` is a roman numeral, while any other lone letter is a letter. Lists
in block quotations, code, and front matter are not changed.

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
lines, the lines of a cell are joined with a space, and the lengths of the dashes always give the relative widths of
the columns:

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
machine are never used. A theme can use other TrueType or CFF fonts, see *Themes*.

Every character that the font of the text lacks is drawn with the first face of a fixed fallback chain that has it:
Liberation (Sans, Serif, or Mono, as the font of the text asks), Noto Sans, Noto Sans Math, Noto Sans Symbols, Noto
Sans Symbols 2, and Noto Emoji. So the status symbols that tools write in reports (✓ ✔ ✅ ☑ ❌ ✗ ⚠), arrows such as
→, mathematical symbols, and emoji are drawn as written. The emoji are monochrome. Only a character that no font of
the chain has, such as a private-use code point or Japanese text, is replaced by a question mark and reported once
(`PM0035`, a warning, and an error in a strict build).

The zero-width space (U+200B) is a place where a long word may break, which is useful for long file names and
identifiers. Kerning is on by default, and justification is off.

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
