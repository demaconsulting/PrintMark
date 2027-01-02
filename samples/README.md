# PrintMark samples

Nine small, original documents that each show one page look PrintMark can produce. Everything in them (names,
numbers, text, pictures) is invented for the samples. Each folder is a complete project: a `printmark.yaml` project
file that lists the parts of the document and its metadata, one or more theme files (`*.theme.yaml`) that define the
page templates, headers, footers, layers and styles, the Markdown content, and the pictures. The pictures are abstract
gradients, charts and illustrations drawn by `tools/make-images.py` (it needs Python with Pillow and is only needed to
regenerate them).

## Building a sample

From the repository root, compile a sample by giving the tool its project file and the PDF to write:

```powershell
dotnet run --project src/DemaConsulting.PrintMark.Tool -f net10.0 -- --project samples/<look>/printmark.yaml --output <look>.pdf
```

`--project` can be left out (the project file is then the first argument), and `--output` can be left out because
each project names its own output file (`output:` in the project, written next to the project file). With the
installed tool the command is `printmark samples/<look>/printmark.yaml --output <look>.pdf`. Add `--strict` to turn
warnings into errors; all nine samples build without warnings. To build all nine with the installed tool:

```powershell
foreach ($look in 'splash-cover', 'divider-pages', 'technical-build-notes', 'manual-badge', 'book-chapters', 'formal-report', 'maintenance-procedure', 'typeset-handbook', 'controlled-form') {
    printmark --project "samples/$look/printmark.yaml" --output "$look.pdf" --strict
}
```

The paths inside a project (Markdown files, theme files, pictures) are relative to the project folder, so the command
works from any working folder. The tool prints one line, `Wrote <file> (<n> pages)`, for each sample.

## The looks

| Folder | Look |
| --- | --- |
| `splash-cover` | Full-page picture cover with a darkening scrim and the title over it |
| `divider-pages` | Solid-color, full-bleed section divider pages between content pages |
| `technical-build-notes` | A regulated, build-notes style document with a double-ruled header |
| `manual-badge` | A manual with a page-number badge in the header and a black cover band |
| `book-chapters` | An A5 book with recto-only chapters, blank versos and Roman front matter |
| `formal-report` | A formal report with a ruled header on the cover too, a plain contents, and framed tables |
| `maintenance-procedure` | A procedure with stacked approval blocks that continue on a second page |
| `typeset-handbook` | A handbook with a hairline contents tree, small capitals, and a solid dot leader |
| `controlled-form` | A controlled procedure with "1." chapter numbers and right-aligned signing labels |

### splash-cover

A cover part built only from page layers: a picture that covers the whole page (`image`, `fit: cover`), a
translucent dark `rect` over it (`opacity`), an accent bar, and a `text` layer that takes the title, the subtitle and
the document number from the project metadata. The cover text is set in Montserrat, which is built in: the title in
ExtraBold (`weight: extra-bold`), the subtitle in Light (`weight: light`), and the document number in Bold. The cover
template has no margins, header or footer. The pages behind it
use an ordinary template with a running title and a footer rule. Features: `kind: cover` parts, `image`, `rect`,
`text` layers, opacity, per-template margins, `start: next`, font weights.

### divider-pages

Each section opens with a divider part: a one-page file in its own part that uses a template with a solid
`background` color, `content: {valign: middle}`, and template-scoped `styles` that turn the heading and text white.
A text layer prints the part label from the file's front matter (`{part.label}`). The cover uses a stripe of three
`rect` layers. The running header shows the current section (`{section}`). Features: `background`, `content.valign`,
scoped `styles`, template `inherits`, part fields, `start: next` (change it to `recto` to place dividers on right-hand
pages and let the tool insert blank pages).

### technical-build-notes

The classic regulated-document look. The header has two lines on each side with a double rule; the footer has a single
rule and mirrored text. The confidentiality cell has two lines: the confidentiality line and the identity of the
document template, "Template: OI-TPL-2207 Rev D". "Page X of Y", counted over the whole document including the cover,
stands on the outer edge, and `valign: bottom` puts it on the second line, level with the template identity. The
template part number and revision are `constants` of the theme, read as `{theme.template-pn}` and
`{theme.template-rev}`, while the document number and revision in the header come from the project metadata, so the two
identities stay apart. The cover is a plain title block with a bordered box that lists the metadata (document number,
revision, author, reviewer, approver, date, status, customer) taken from the project metadata. Headings are numbered 1,
1.1, ... . Features: header and footer rows with `odd`/`even` sets, `rule: {style: double}`, mirrored margins with
gutter, `{page}`/`{pages}`, theme `constants` read as `{theme.*}` fields, cell and row `valign` in the footer,
`heading-numbers`, text and `rect` layers in the content box (`of: content`), `justify`, `styles.table` (blue header
with white text, striped rows, horizontal rules), `styles.caption` and `styles.figure`, numbered `Table:` captions, a
26-row table that continues on the next page with its header repeated, a PNG chart at `{width=60%}` with an alt-text
caption, a fenced `mermaid` diagram (drawn as vector graphics with real text), a page of a PDF file
(`images/ocu-sheet.pdf#page=2`) and a Visio drawing (`images/boot-sequence.vsdx`), which CanvasNet draws as pixels
(`tools/make-formats.py` writes both files; it needs only Python). A small SVG composition (`images/build-evidence.svg`)
has a `<style>` element with class and id rules, two linear gradients, two clip paths, and `<image>` links to the PNG
chart and to the page of the PDF file; it is drawn as one vector drawing (real text, shadings, clips) that holds the two
linked files as images. The "Release automation" chapter shows code blocks with syntax highlighting and fence attributes
(`{.csharp line-numbers highlight=14-17 caption="..."}`, `wrap=false`, `font-size`) in C#, PowerShell, YAML, JSON and
XML, `::: note` and `::: warning` admonition boxes, and the theme keys `styles.code` (`tokens`) and
`styles.admonitions`. It also shows a glossary as a definition list, a release checklist as a task list (☐ and ☑ boxes),
and superscript and subscript in the units of a data sheet paragraph. Footnotes (a definition with two paragraphs under
the fault codes table, and a definition and an inline note in the units) stand at the bottom of their pages. A table of
requirement ids and test names shows long tokens that break at their underscores and capital letters. An `appendix` part
(`appendix: true`) at the end has two lettered appendices ("Appendix A Pinned toolchain", "Appendix B Calibration
limits") with sections A.1, A.1.1 and B.1, listed in the contents and the bookmarks with the same labels. Numbered
cross-references (`@tbl:matrix`, `@fig:times`, `@sec:faults`, and `@sec:limits` with `[@sec:limits, page]`, which is an
appendix) print "Table 1", "Figure 3", "Section 6.3", and "Appendix B on page 17" as links, and the labels are written
on the captions and headings. The build-time chapter has TeX math: inline equations such as `$T$` and `$1/(1-p)$`, an
unnumbered display equation (`$$T = t_1 + t_2 + ...$$`), and a numbered one (`$$...$$ {#eq:expected}`) with its number
"(1)" on the right and a reference `@eq:expected` that prints "Equation 1" as a link. A heading
(`## Expected run time $E[T]$`), a table caption, and the cells of a table with a fraction in its header
(`Factor $\frac{1}{1-p}$`) have math too, which the table of contents and the list of tables show. The equations are
drawn as vector graphics with real text and are read aloud as their TeX. The release checklist draws a Mermaid diagram
that is written as a Pandoc fence (`{.mermaid caption=...}`), the same figure as the plain form.

The metadata lists the authors, reviewers and approvers as lists of `{name, role, company}` and has a `revisions` list.
A `kind: revisions` part prints the revision history as a table, and a `kind: signatories` part prints one table per
group of signers with a line to sign and a line to date on; the approvers do not fit one page, so the group continues on
the next page with its heading and column header repeated. The `signatories:` section of the theme sets the groups,
columns and widths, the row height, the lines, and the invisible e-signature anchors (`\s1\`, `\d1\`, ... in tiny white
text on each signature and date line; write them in single quotes in YAML). The project also sets `pdfa: a3u` (the file
is identified as PDF/A-3u and checked with the PDF/A checker) and `attachments` (the Markdown sources and the project
and theme files are embedded in the PDF with the relationship `Source`, under names relative to the project folder, so
the file is the same whatever folder the build runs in).

### manual-badge

A consumer-manual look: the page number sits in a dark badge in the outer corner of the header (on the left for
left-hand pages and on the right for right-hand pages), next to the running title. The cover has a black band across the
top with the title in white and an accent tab. Features: header cell `box` (`background`, `padding`, `min-width`),
`odd`/`even` header sets, mirrored margins, a full-width `rect` as a cover band, `text` layer `valign` and `padding`,
block quotes as warning notes, `styles.table` (navy banner header, grid borders), `styles.caption` and `styles.figure`,
a table whose header repeats on the next page, PNG figures (the second one at `{width=60%}`) and a Mermaid diagram,
drawn as vector graphics with real text. The cover also carries an approvals block: a `kind: signatories` layer in the
cover template (`groups`, `columns`, `border`) that prints the authors and approvers from the metadata with signature
and date lines.

### book-chapters

A small A5 book. The chapters are `chapters/*.md`, one part each (`each-file: true`), every chapter starts on a
right-hand page (`start: recto`), and the tool inserts a blank left-hand page (template `blank`) when needed. The first
page of each chapter uses an `opener` template (`first-template`) with a banner picture taken from the chapter's front
matter (`hero`, read as `{part.hero}`) and the chapter title. Page numbers use two runs: the cover, the blank page and
the preface are numbered in lower Roman (i, ii, iii), and the first chapter restarts at 1 in Arabic; the PDF page labels
match. Features: `each-file`, `start: recto`, `defaults.blank-template`, `first-template`, `page-runs`, `restart`,
`numbered: false`, `{part.*}` fields, `image` layers with a field path, mirrored margins on A5.

Note: the book project sets `resource-path: [.]` so that the picture paths written in the chapter files are found
relative to the project folder.

### formal-report

A short, formal report about a fictitious fruit cooperative that uses the layout features for headers, contents, and
tables. The header has a rule that stands 7 points under its row (`rule: {offset: 7pt}`), the row and its rule are 6
points wider than the text on each side and the footer 12 points narrower (`inset`), the page number is a boxed cell
centered in its box (`align: center`), and the two-line cell of the footer is aligned right (`align: right`). The cover
is a `kind: cover` part whose template inherits the default template and says `header: inherit` and `footer: inherit`,
so that the cover shows the header and footer (the built-in cover has none); the contents template does the same. The
contents print without page numbers (`navigation.toc.page-numbers: false`), with a corner glyph before the entries of
levels 2 and 3 (`connector`), an indent of its own for each level (`indent` on `toc-1` to `toc-3`), and capitals for the
title and the first level (`text-transform: uppercase`, which the first-level headings use as well). The revision
history and the signatures are `toc: false` parts: they are in the document and its outline but not in the contents. The
tables have the frame and the lines between the columns (`borders: vertical`), a frame color of their own
(`outer-border-color`), cell text in the middle of the row (`valign: middle`), stripes that start at the first body row
(`stripe-start: odd`), a padding of four sides (`padding: [4, 8, 6, 6]`), and 96% of the content width (`width: 96%`);
the signatory and revision tables follow the same style but fill the width. The metadata also has a `custom-properties`
block with two facts (`Company` and `Revision`, expanded from the metadata) that are written to the XMP metadata of the
file, which keeps it valid PDF/A-3. Features: header `rule.offset`, `inset`,
cell `align`, `header: inherit`, `navigation.toc` options, `text-transform`, the part key `toc`, the `custom-properties`
key, and the table keys
above.

### maintenance-procedure

A short maintenance procedure for a fictitious LED beacon, set the way a controlled document often is: the approvals are
written as a paper form, not as a table. The cover (a `kind: cover` part whose template inherits the default template
and says `header: inherit` and `footer: inherit`) has a letter-spaced title (`letter-spacing` on `cover-title` and
`cover-id`) and a `signatories` layer with `layout: stacked` and rows of its own: a label, a signature line of 30
characters, `[Date]{.label}`, and a date line. The box of the layer has no height: it takes the height of its approvers
and ends 0.4 inch above the foot of the content area (`bottom`), growing upward to `max-height: 3.4in` at most, and a
text layer above it (`bottom: {above: approvals, gap: 6pt}`) follows its top. The document has five approvers, so the
approvers that do not fit continue, whole, on the page after the cover under "Approvals (continued)"
(`continuation-template` and `continued-marker` can name that page and its marker). The signatories part uses the
theme's rows in the same layout, with `line: {style: underscore}` (the lines are artifacts, the anchors `\s1\` and
`\d1\` stay on them). The label before each line is the heading of the signer's group, written with `{group:90pt}`: the
field has a width, so the signing lines of "Prepared by:", "Reviewed by:", and "Approved by:" start at the same place,
and the rows under the line are indented to it with `{gap:90pt}`. The headings above the groups are off
(`group-headings: false`), as the label is in the rows; the group that has nobody keeps its heading with
`show-heading: true`. A signer without a role simply has no role row, `signer-gap` separates the blocks, and the extra
group that has nobody prints its `empty` text with a
character style, inset by `empty-text`. The header cells use `[Document: ]{.label}{docnumber}` (character styles under
`styles.spans`: bold labels, an italic placeholder on a tinted panel, small capitals made from `text-transform` and a
smaller `size`, and a monospaced unit); the text uses the same classes (`[the date of the visit]{.placeholder}`,
`[42 V]{.unit}`). Headings and contents entries start their titles in a column after the numbers
(`heading-numbers: {gap: [28, 36, 44]}`, `navigation.toc.number-gap`), code in running text keeps one size
(`styles.inline-code: {size: 9.5}`), lists have their own line height (`styles.list`), and the body starts at the rule
of the header (`rule: {content-gap: 0}`). Features: `signatories.layout`, `rows`, `row-style`, `signer-gap`,
`group-headings`, `show-heading`, row widths (`{group:90pt}`) and `{gap:90pt}`,
`line.style`, `empty-text`, a signatories layer with `layout`, `rows`, and `max-height`, a layer placed above it
(`bottom: {above: id}`), `styles.spans`, `letter-spacing`, `heading-numbers.gap`, `navigation.toc.number-gap`,
`styles.inline-code`, `styles.list.line-height`, and `rule.content-gap`.

### typeset-handbook

A short handbook for a fictitious harbor lamp, set with the finer points of a typeset document. The contents are the
showpiece: the title and the second level are in small capitals (`font-variant: small-caps`; the title keeps the default
size of 80%, the second level uses `small-caps-size: 82%`), the second and third level hang from a hairline tree that
the layout draws (`connector: {style: line, width: 0.5pt, length: 8pt, levels: [2, 3]}`: a stem and a tick, no glyph),
the leader is a solid run of dots that touch one another and end at the same place on every line
(`leader: {glyph: ".", spacing: 0}`), and the titles of each level start one space after its widest number
(`number-gap: [0, 0, 0]`, which is the smallest gap the contents allow). The chapter titles start their pages and keep
the space above them there (`h1: {start: next, keep-space-at-top: true}`, and the title of the contents inherits the
flag), so the title of the contents and the chapter titles stand at the same place on their pages. A character style
(`term`) is in small capitals of 85% of the size inside the text, and the cover identifier is in small capitals with
letter spacing. The signatories part uses the stacked layout with `row-gap: 4`, which opens the rows of each signer
(name, role, company) by four points. Features: `font-variant`, `small-caps-size` (on styles and in `styles.spans`),
`keep-space-at-top`, `navigation.toc.connector` with `style: line`, `width`, and `length`, `navigation.toc.leader` as a
map with `spacing`, `navigation.toc.number-gap`, and `signatories.row-gap`.

### controlled-form

A short change control procedure for a fictitious water works, set in the house look of a controlled document. The
chapters are numbered "1.", "2.", and the levels below "1.1" and "1.1.1": `heading-numbers.suffix` is `[".", "", ""]`,
so the point follows the number of level 1 only and is never put before the next number, and a reference in the text
(`@sec:records`) still says "Section 4". The contents show "1." as well, and so do the bookmarks. The chapter headings
are left aligned and blue, while the titles of the generated parts (the contents, the revision history, and the
signatures) are centered, bold, and black (`toc-title`, `revisions-title`, and `signatories-title`, each starting from
the style it falls back to). The tables have a centered header over left aligned and right aligned columns
(`styles.table.header-align: center`, while the `---:` marker of the Markdown still right aligns the data of its
column), and so does the revision history. The signatures are a paper form: the label of each group (`Prepared by:`,
`Reviewed by:`) stands in a field with a width and an alignment word (`{group:90pt:right}`), so the labels end at one
place and the signing lines start at one place, and the rows under the line are indented to it with `{gap:96pt}`.
Features: `heading-numbers.suffix`, `revisions-title`, `signatories-title`, `toc-title`, `styles.table.header-align`,
the alignment word of a signatory row field, a `kind: revisions` and a `kind: signatories` part, a numbered
cross-reference, and a plain cover.

## Navigation in the samples

The build notes and the manual open with a generated contents page (`kind: toc`) followed by a list of tables
(`kind: list-of-tables`; the build notes also have a `list-of-figures`). The page numbers are the real page labels and
every entry is a link to its heading, table or figure; the PDF also gets bookmarks (an outline) from the headings. Both
samples link between their Markdown files: in the build notes, `release-checklist.md` and `build-notes.md` use
`file.md#anchor` links, a bare `file.md` link and an in-file `#anchor` link; in the manual,
`reference/quick-reference.md` links back with `../manual.md#making-coffee`. The book sample has no contents part,
because its chapter titles come from the front matter and are not headings, so a contents page would list only the
sections.

## Known limits seen in these samples

- Pictures in running text are not placed (a figure must be a paragraph of its own); the pictures in the two
  document samples are drawn from files next to the Markdown, and the diagrams are drawn from fenced `mermaid` blocks as
  vector graphics (when the tool follows links, its default; with `--file-access within` or `--allow-root` they are
  drawn as pixels).
- A pipe table with a source line longer than 72 characters takes its column widths from the dashes of the separator row
  only when the dash counts differ (the Pandoc rule); a separator with equal dashes in every cell, or at most three,
  asks for no ratio and the content decides the widths (the longest word at least, the text on one line at most).
- A header or footer cell merges over the cells of the theme it extends; use `center: none` to remove a cell that the
  parent theme defines.
