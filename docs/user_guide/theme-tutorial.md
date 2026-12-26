# Theme Tutorial

This chapter builds a theme one step at a time. It starts with the pages that PrintMark makes without any theme and ends
with a cover, a table of contents, styled tables, signature blocks, and a draft watermark. Each step shows the YAML that
you add, then the page that it produces, so you can see what every key does before you read about it in the reference
chapters.

The document is a short, fictional planting guide called *Orchard Notes*. Its text is the same in every step: a page of
headings and a list, a long table of weekly tasks that rolls over onto a second page, a figure with a caption, a code
block with a note, and the metadata that fills the header, the footer, and the cover.

## How to Read the Steps

Every step is one small theme file. The project of step *N* lists the files of steps 2 to *N* in the order of the
steps, so each file holds only what is new, and a later file wins where it sets the same key (see *Themes*, the section
on layering). The files that you see here are the files of the example project in `docs/user_guide/figures/tutorial/`
of the repository. The build of this guide compiles that project once for each step with the same PrintMark that
builds the guide, and draws the pages of the result as the figures of this chapter, so every picture shows what the
YAML above it really does.

A step has three parts: the YAML to add, a figure of the page, and a note on what changed with a pointer to the chapter
that describes the keys. Every theme file starts with the line `printmark-theme: 1`.

## Step 1: The Default Output

Start with a project and no theme. The metadata of the document is in a file of its own, and the four chapters are
parts that each start on a new page, so that the pages in the next figures stay in the same place from step to step:

```yaml
printmark: 1
strict: true
metadata-files: [metadata.yaml]
parts:
  - {id: text, files: [text.markdown]}
  - {id: table, files: [table.markdown], start: next}
  - {id: figure, files: [figure.markdown], start: next}
  - {id: code, files: [code.markdown], start: next}
```

The built-in theme sets US Letter pages with one-inch margins, Liberation Sans text, a header with the title, and a
footer with "Page 1 of 5". The figure shows the top of the first page:

![The first page with the built-in theme: a running header with the title, a large heading, body text, a second-level
heading with a paragraph, and a bulleted list](tutorial-01-default.png){width=65%}

Nothing here needed a theme. Read *Getting Started* for how a project is compiled, and *Writing Markdown* for what the
text can contain.

## Step 2: Page Size and Margins

The first theme file changes the page. A theme describes pages as *page templates*; the template named `default` is the
one that the text pages use, so this file sets its size and margins:

```yaml
printmark-theme: 1
page-templates:
  default:
    size: a4
    margins: {top: 30mm, bottom: 28mm, left: 32mm, right: 32mm}
```

The pages are now A4, and the text column is narrower than before, with wider margins on the left and on the right:

![A whole A4 page with the running header at the top, a heading, text between wide side margins, and the footer at the
bottom](tutorial-02-page.png){width=60%}

A margin is a length, so `1in`, `25mm`, and `72` all work. See *Page Templates and Numbering*, the sections on
templates and on page size and margins.

## Step 3: Fonts and Typography

The second file changes the text. The `body` style sets the font, the size, the color, and the line height of
paragraphs, and `typography` sets how a paragraph is broken into lines. A palette color is defined once under `palette`
and used as `$ink` wherever a color is allowed:

```yaml
printmark-theme: 1
palette:
  ink: "#26332B"
typography: {kerning: true, justify: true, widows: 2, orphans: 2}
styles:
  body: {font: Liberation Serif, size: 11, color: $ink, line-height: 1.5, space-after: 8}
```

The body text is now a serif face at 11 points, with a looser line height and a soft green-black color, and both edges
of the paragraphs are straight:

![Paragraphs in Liberation Serif with justified lines, under a heading in the sans-serif heading style, followed by a
bulleted list](tutorial-03-typography.png){width=90%}

The built-in fonts come from the Fonts packages: Liberation Sans, Liberation Serif, and Liberation Mono, Noto Sans,
Montserrat, and the Noto
families that supply symbols and emoji; a theme can also name font files of its own, and a style can ask for a weight
such as `light` or `extra-bold`. See *Themes*, the sections on fonts, font weights, typography, and text styles.

## Step 4: Headings

The third file styles the headings and numbers them. It adds a second palette color, `leaf`, and gives the three
heading levels that the guide uses a size, a color, and the space around them. `heading-numbers` switches the numbers
on, to the depth of three levels, and `gap` says how far the heading text starts from its number on each level:

```yaml
printmark-theme: 1
palette:
  leaf: "#2F6B3A"
heading-numbers: {enabled: true, depth: 3, format: "{1}.{2}.{3}", gap: [30, 38, 46]}
styles:
  h1: {size: 24, color: $leaf, space-before: 26, space-after: 10}
  h2: {size: 16, color: $leaf, space-before: 18, space-after: 6}
  h3: {size: 12.5, color: $ink, space-before: 12, space-after: 4}
```

The headings are green and numbered "1", "1.1", and "1.1.1", with the titles lined up one level after another:

![Numbered headings of three levels: a green level-one heading numbered 1, a green level-two heading numbered 1.1, and a
dark level-three heading numbered 1.1.1](tutorial-04-headings.png){width=75%}

See *Themes*, the section on heading numbers, and *Project Files*, where a project turns numbers on for every theme.

## Step 5: Header and Footer

The fourth file defines the running header and footer of the `default` template. A row is a list of cells (`left`,
`center`, and `right`), and a cell is text with fields in braces. A field such as `{title}` reads the metadata of the
document, `{page}` and `{pages}` read the page number and the page count, and `{theme.owner}` reads a *constant* that
the theme defines under `constants`, so the text of a company or a form number belongs to the theme and not to each
document. A field may carry a fallback after a bar, as in `{version|1.0}`:

```yaml
printmark-theme: 1
constants: {owner: Orchard Lane Press}
styles:
  furn: {size: 8.5, color: "#52606D", line-height: 1.3}
page-templates:
  default:
    header:
      valign: bottom
      rule: {style: single, color: $leaf, thickness: 1pt}
      all:
        left: ["{title|Document}", "{theme.owner}"]
        right: "Version {version|1.0}"
    footer:
      valign: top
      rule: {style: single, color: $leaf, thickness: 1pt}
      all:
        left: "{subtitle|}"
        center: none
        right: "Page {page} of {pages}"
```

The left cell of the header has two lines, and `valign: bottom` makes the shorter cell on the right stand on the
same bottom line instead of at the top. A rule separates each row from the text, and `center: none` removes the page
number that the built-in footer has in the middle:

![The top and the bottom of one page: the header has the title and the owner on two lines at the left, the version at
the right, and a green rule below; the footer has a green rule, the subtitle at the left, and the page number at the
right](tutorial-05-header-footer.png)

See *Page Templates and Numbering*, the sections on headers and footers and on vertical alignment, and *Metadata and
Fields* for the fields and the constants.

## Step 6: A Cover Page

A cover is a part of the project that uses the page template `cover`, and the template draws the page with *layers*:
rectangles, text, and rules placed in boxes. The fifth file gives the cover a colored band at the top, a title block
that stands on a fixed line, a short rule, and three lines of metadata. The text of a layer reads the same fields as a
header does. The project gets one more part before the text:

```yaml
parts:
  - {id: cover, kind: cover}
  - {id: text, files: [text.markdown], start: next}
```

The theme file:

```yaml
printmark-theme: 1
styles:
  cover-title: {size: 36, bold: true, color: $leaf, line-height: 1.1, space-after: 10}
  cover-sub: {size: 16, color: $ink}
  cover-meta: {size: 10, color: $ink, space-after: 4}
page-templates:
  cover:
    layers:
      - {id: band, kind: rect, fill: $leaf, box: {left: 0, right: 0, top: 0, height: 1.2in}}
      - id: title
        kind: text
        box: {left: 32mm, right: 32mm, top: 3.2in, height: 2.2in}
        valign: bottom
        text:
          - {style: cover-title, text: "{title|Untitled}"}
          - {style: cover-sub, text: "{subtitle|}"}
      - {id: rule, kind: rect, fill: $leaf, box: {left: 32mm, width: 1.2in, top: 5.7in, height: 0.05in}}
      - id: meta
        kind: text
        box: {left: 32mm, right: 32mm, top: 6in, height: 1in}
        text:
          - {style: cover-meta, text: "Version {version|-}"}
          - {style: cover-meta, text: "{date|-}"}
          - {style: cover-meta, text: "{theme.owner}"}
```

The cover inherits the size of `default`, so it is A4 as well, and it has no header or footer:

![The upper part of a cover page with a green band across the top, the title Orchard Notes and its subtitle, a short
green rule, and the version, the date, and the owner below](tutorial-06-cover.png){width=70%}

See *Page Templates and Numbering*, the sections on layers and on covers.

## Step 7: A Table of Contents

A contents page is a part too, and the theme styles it under `navigation.toc` and with the styles `toc-1`, `toc-2`, and
so on, one for each heading level. The project lists the contents between the cover and the text:

```yaml
parts:
  - {id: cover, kind: cover}
  - {id: contents, kind: toc, title: Contents, depth: 3, start: next}
  - {id: text, files: [text.markdown], start: next}
```

The sixth file sets the dots between a title and its page number, the indent of each level, and a *connector* that draws
a hairline corner before the entries of the second and the third level:

```yaml
printmark-theme: 1
navigation:
  toc:
    leader: {glyph: ".", spacing: 4}
    indent: 18
    page-gap: 8
    connector: {style: line, color: $leaf, width: 0.5pt, length: 8pt, levels: [2, 3]}
styles:
  toc-title: {color: $leaf}
  toc-1: {bold: true, space-before: 8}
  toc-2: {size: 10.5}
  toc-3: {size: 10, color: "#52606D"}
```

The first level is bold with room above it, and each deeper level is smaller and hangs from a green line:

![A contents page: bold first-level entries with section numbers, dotted leaders, and page numbers at the right, and
indented second and third-level entries that hang from a thin green line](tutorial-07-contents.png)

See *Links, Contents, and Bookmarks*, the section on the look of a table of contents.

## Step 8: Tables That Roll Over

Every table has the same style, `table`. The seventh file gives it a colored header row, light stripes, thin lines
between the rows, and more room inside the cells. `repeat-header` is what the next page needs: when a table does not fit
on a page, the header row is written again at the top of the next one, so the columns are still labeled:

```yaml
printmark-theme: 1
styles:
  table:
    size: 9.5
    header-fill: $leaf
    header-color: "#FFFFFF"
    header-rule-width: 0
    stripe-fill: "#EEF3EA"
    borders: horizontal
    border-color: "#C5D1BC"
    padding: [4, 6]
    repeat-header: true
    caption: above
```

The table of weekly tasks has 40 rows and does not fit on one page. The figure shows the end of the first page and the
start of the second:

![Two parts of two pages divided by a dashed line: above it, the last rows of a striped table and the page footer; below
it, the running header of the next page and the green header row of the table, repeated above the next
rows](tutorial-08-table-rollover.png){width=72%}

The key `caption: above` puts the caption (here "Table 1: Weekly care tasks for the orchard") over the table, and
`stripe-fill` and `borders` set the look of the rows. See *Themes*, the section on tables.

## Step 9: Figures and Captions

A paragraph that holds one picture is a figure, and its caption is the text of the picture in square brackets. The
eighth file places the figure and styles its caption: the caption goes below the picture, its label is "Fig. 1: ", and
its text is small, italic, and gray, with a bold label:

```yaml
printmark-theme: 1
styles:
  figure: {align: center, caption: below, label: "Fig. {n}: ", space-before: 8, space-after: 12}
  caption: {size: 9, italic: true, color: "#52606D", space-before: 6, space-after: 4, label-bold: true}
```

The picture of the orchard plan is a plain SVG file; PrintMark draws it, and numbers its caption:

![A figure: a sketch of an orchard with a path, a shed, and three rows of trees, and its caption below it in small
italic type](tutorial-09-figure.png)

See *Themes*, the section on captions and figures, and *Writing Markdown* for the attributes of a figure.

## Step 10: Code Blocks

A fenced code block uses the `code` style. The ninth file gives it a tinted panel and padding, a color for the
highlighted line, and colors for the kinds of text that the built-in highlighter knows (the `tokens`), so the keys, the
strings, the numbers, and the comments of the YAML example are told apart:

```yaml
printmark-theme: 1
styles:
  code:
    size: 9
    line-height: 1.3
    background: "#EEF3EA"
    padding: 8
    highlight: "#FFF3B0"
    tokens: {property: "#2F6B3A", string: "#8A4B14", number: "#7A3E9D", comment: "#6B7A66"}
```

The block has a numbered caption, and the third line of the example is highlighted by the fence option `highlight="3"`:

![A listing with the caption Listing 1 above a tinted code block of YAML, with colored keys, strings, and numbers and
one highlighted line](tutorial-10-code.png)

See *Themes*, the section on code, and *Writing Markdown* for the fence options.

## Step 11: Signatories and DocuSign Anchors

A `signatories` part prints a block of signers that the metadata lists (`author`, `reviewer`, and `approver`). The theme
chooses the layout and the columns, and it controls the *anchors*: invisible text such as `\s1\` that an e-signature
service like DocuSign finds in the PDF file and replaces with a signature field. The project gets a part for the
signatures:

```yaml
parts:
  - {id: code, files: [code.markdown], start: next}
  - {id: signatures, kind: signatories, start: next, toc: false}
```

The tenth file lays the signers out as a table with four columns, makes the rows taller, and writes the anchors, which
are white and 3 points high by default, in a visible red so that you can see where they go. Use the default color in a
real document:

```yaml
printmark-theme: 1
signatories:
  title: Approvals
  layout: table
  columns:
    - {field: name, header: Name, width: 24}
    - {field: role, header: Role, width: 22}
    - {field: signature, header: Signature, width: 30}
    - {field: date, header: Date, width: 14}
  row-height: 40
  anchors: {enabled: true, signature: '\s{n}\', date: '\d{n}\', color: "#C0392B", size: 7}
```

Each signer has a line to sign and a line for the date, and the anchor of each line (`\s1\` and `\d1\`, `\s2\` and
`\d2\`, and so on) stands where the line starts:

![The start of a signature page: the heading Approvals and two groups (Authors and Reviewers), each with a green header
row and one signer with a signature line and a date line, marked with a red anchor text](tutorial-11-signatories.png)

See *Signatories, Revisions, and Attachments*.

## Step 12: Revisions

A `revisions` part prints a table of the changes of the document from the metadata key `revisions`. Each entry is a
version, a date, a description, and an author:

```yaml
revisions:
  - {version: "1.0", date: 2025-10-06, description: First planting guide for the young rows., author: A. Quill}
  - {version: "1.1", date: 2025-12-15, description: Adds the winter pruning notes., author: A. Quill}
  - {version: "1.2", date: 2026-03-01, description: Adds the watering log and the orchard plan., author: B. Carter}
```

The project adds the part before the signatures, and the eleventh file names the columns and puts the newest entry
first:

```yaml
parts:
  - {id: history, kind: revisions, start: next, toc: false}
  - {id: signatures, kind: signatories, start: next, toc: false}
```

```yaml
printmark-theme: 1
revisions:
  title: Revision History
  newest-first: true
  columns:
    - {field: version, header: Rev, width: 8, align: center}
    - {field: date, header: Date, width: 16}
    - {field: description, header: Change, width: 50}
    - {field: author, header: By, width: 16}
```

The table uses the table style of step 8, so it matches the other tables of the document:

![The revision history: a green header row with the columns Rev, Date, Change, and By, and three entries with the newest
version on top](tutorial-12-revisions.png)

See *Signatories, Revisions, and Attachments*.

## Step 13: A Background and a Watermark

The last file draws on every page. `background` gives the pages a warm paper color, behind the text. A layer of the kind
`watermark` is centered text, turned by 45 degrees and drawn faintly over the page, and its `when` key shows it only
when the metadata key `draft` has a value, so the same theme prints a clean page for a release:

```yaml
printmark-theme: 1
styles:
  draft-mark: {size: 96, bold: true, color: "#B03A2E"}
page-templates:
  default:
    background: {color: "#FFF8E7"}
    layers:
      - id: draft
        kind: watermark
        text: DRAFT
        style: draft-mark
        align: center
        valign: middle
        when: "{draft|}"
        z: over
        opacity: 0.15
```

The project of this step sets the metadata `draft: DRAFT`, and the pages show the mark:

![A text page on a warm paper-colored background with the word DRAFT in large faint red letters turned diagonally across
the page](tutorial-13-background.png){width=60%}

The `z: over` key paints the mark over the text, and `opacity` keeps the text readable. See *Page Templates and
Numbering*, the sections on layers and on backgrounds.

## The Whole Theme

Twelve small files make a theme. To use them together, list them in a project in the order of the steps:

```yaml
theme:
  - 02-page.theme.yaml
  - 03-typography.theme.yaml
  - 04-headings.theme.yaml
  - 05-header-footer.theme.yaml
  - 06-cover.theme.yaml
  - 07-contents.theme.yaml
  - 08-tables.theme.yaml
  - 09-figures.theme.yaml
  - 10-code.theme.yaml
  - 11-signatories.theme.yaml
  - 12-revisions.theme.yaml
  - 13-background.theme.yaml
```

To ship them as one theme, copy the keys into a single file, or write each file with an `extends` line that names the
file before it, so that a project needs to name only the last one.

## Where to Go Next

Each step has a reference chapter that lists every key of its area: *Themes* for fonts, styles, headings, tables, and
captions; *Page Templates and Numbering* for pages, headers, footers, layers, and covers; *Links, Contents, and
Bookmarks* for the contents page; and *Signatories, Revisions, and Attachments* for the signature blocks. The built-in
help carries the same keys, with examples that the tool compiles: run `printmark help theme` to start.
