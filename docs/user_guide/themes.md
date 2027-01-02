# Themes

A theme decides how a document looks: the colors, the fonts, the style of every kind of block, and the pages with their
headers, footers, and covers. A theme is a YAML file, and PrintMark layers several of them, so a theme for a whole
organization can be refined by a theme for one document. This chapter describes the theme keys that style the content.
*Page Templates and Numbering* describes the pages.

Every theme key is also documented in the built-in help cards, each with a working example (most compile; the ones that
need font or picture files, or that exclude each other, are checked by binding them as a theme):
`printmark help theme` lists the child cards, `printmark help --tag theme` lists them all, and
`printmark help --search "table border"` finds the card for a key.

## A Theme File

A theme file starts with the version line, then any of these keys:

```yaml
---
printmark-theme: 1
name: Orchid
extends: default
palette: {ink: "#1A1A1A", accent: "#1D3557"}
typography: {kerning: true, justify: false, widows: 2, orphans: 2}
heading-numbers: {format: "{1}.{2}.{3}", depth: 3}
styles:
  body: {size: 10.5, color: $ink}
  h1: {size: 18, color: $accent}
page-templates:
  default:
    margins: {top: 1in, bottom: 1in, left: 1in, right: 1in}
```

| Key | Meaning |
| ------------------- | --------------------------------------------------------------------------------- |
| `printmark-theme` | Required; this release reads `1` |
| `name` | A name for people; it is not used for anything else |
| `extends` | `default` for the built-in theme, or the path of another theme file |
| `palette` | Named colors |
| `fonts` | Custom font families |
| `constants` | Fixed texts of the theme that fields read as `{theme.name}`, see *Constants* |
| `typography` | Kerning, justification, widow lines, and orphan lines |
| `heading-numbers` | The format, depth, gap, suffix, and appendix style of section numbers |
| `navigation` | The bookmarks of the PDF file and the table of contents, see *Links, Contents, and Bookmarks* |
| `signatories` | The signature blocks, see *Signatories, Revisions, and Attachments* |
| `revisions` | The revision history, see *Signatories, Revisions, and Attachments* |
| `styles` | The style of every kind of block |
| `footnotes` | The numbers and notes of footnotes and the rule above them, see *Footnotes* |
| `cross-references` | The words, delimiters, and look of numbered cross-references, see *Cross-References* |
| `defaults` | The page templates that parts use when they name none |
| `page-templates` | The pages, see *Page Templates and Numbering* |

Every theme file extends something: a theme with no `extends` still builds on the built-in theme, because the built-in
theme is the lowest layer of every document. Write `extends: default` to say so, or `extends: base.theme.yaml` to build
on another file, whose path is relative to the theme file. A chain of themes may be at most eight deep, and a theme that
extends itself, directly or through the others, is an error (`PM0020`).

Each theme is merged on top of the chain that it extends, so `extends: default` puts the whole built-in theme just under
that file, above every layer that came before it. When several themes are meant to layer, as the `--theme` files of one
command do, leave `extends` out of the later files (or name the earlier file that they refine); a later theme that
writes `extends: default` gives back the built-in value of every key that the earlier themes changed.

## Layering

PrintMark builds the theme of a document by merging layers, from the lowest to the highest:

1. The built-in `default` theme.
2. The theme files of the project, in the order of its `theme` list, each preceded by the chain that it extends.
3. The theme files of the command line, in the order of the `--theme` options.
4. The `heading-numbers` of the project, when it enables them.
5. The `overrides` of the project.
6. The command-line options `--page-size`, `--justify`, and `--number-headings`.

Layers are merged before anything is checked, so a layer can change one value deep in a tree without repeating the rest:
maps merge by key, a scalar or a list replaces the value below it, and the word `none` removes whatever the lower layers
have. A list of `layers` in a page template is merged by `id` instead of replaced: a layer with the `id` of a lower
layer is merged over it, so `{id: banner, enabled: false}` switches a layer off, and every other layer is appended. The
`constants` of a theme (see *Constants*) layer the same way as the rest of the theme. Page templates merge by name, so
a template of your theme named `cover` or `toc` also carries the `header: none` and `footer: none` of the built-in
template of that name; write `header: inherit` and `footer: inherit` in it to show the header and footer of the
template it inherits (see *Showing the Header and Footer on a Cover* in *Page Templates and Numbering*).

```yaml
# base.theme.yaml
styles:
  h1: {size: 20, color: "#1D3557"}
  h2: {size: 15}
```

```yaml
# report.theme.yaml
extends: base.theme.yaml
styles:
  h1: {size: 24}        # the color of the base theme stays
  h2: none              # back to the built-in h2
```

A wrong value is an error (`PM0012`) with the file and line, and a project with an error is not compiled; so is a theme
file that cannot be read or is not valid YAML. A negative margin is a wrong value too, and so is an `inherits` that is
not a single template name: the error names the key. A key that PrintMark does not know is a warning (`PM0013`) that
names the closest known key, for example "Unknown key 'colors' in the style 'body'; it is ignored. Did you mean
'color'?", and the document is still written; with `--strict` the warning is an error. The message names the theme file
that holds the key and its line, also when several theme files are layered. Keys that start with `x-` are never
reported. A key that a later release will honor is a warning (`PM0017`) and its value is ignored: `content.columns` of a
page template (PrintMark has no multi-column flow).

## Colors and Lengths

A color is `#RRGGBB`, six hexadecimal digits, or `$name` for a color of the palette. The palette is read from the merged
layers, so a theme can use a name that a lower theme defines:

```yaml
palette: {ink: "#1F2933", accent: "#1B4F72"}
styles:
  h1: {color: $accent}
```

Quote a color in YAML, because `#` starts a comment. A length is a number with a unit: `12` or `12pt` for points,
`0.5in`, `10mm`, `2cm`, or `45%` of a reference length, such as the width of the page or of the content. The `em` unit,
a multiple of the font size, is valid for spacing only. Sizes and spacing in `styles` are plain numbers in points,
except that `letter-spacing` also takes a length (see *Text Styles*). The `offset` and `content-gap` of a rule, the
`gap` of the heading numbers, the `number-gap` of the contents, the `inset` of a header or footer, and the `signer-gap`,
`line.length`, `line.drop`, and `empty-text.inset` of the signatories take absolute
units only (`pt`, `mm`, `cm`, and `in`), because a running header and a number column have no reference length for a
percentage or an `em`.

## Fonts

The built-in families come from the Fonts packages, each in regular, bold, italic, and bold italic: `Liberation Sans`,
`Liberation Serif`, and `Liberation Mono`, `Noto Sans`, and `Montserrat` (a geometric sans-serif face with the real
bold, italic, and bold italic faces, which you can name without a `fonts` entry or a font file), and `Noto Sans Math`,
`Noto Sans Symbols`, `Noto Sans Symbols 2`, and `Noto Emoji` (monochrome), which have one face. A style chooses a
family with `font`. The `fonts` key adds families of your own:

```yaml
fonts:
  Inter:
    regular: fonts/Inter-Regular.otf
    bold: fonts/Inter-Bold.otf
    italic: fonts/Inter-Italic.otf
    bold-italic: fonts/Inter-BoldItalic.otf
styles:
  body: {font: Inter}
  h1: {font: Inter}
```

The name under `fonts` is the family name for `font`, and it is not case-sensitive. A family needs a `regular` face; the
other faces are optional, and a family may also state a file for every other weight (`light`, `extra-bold-italic`, and
so on; see *Font Weights*). When a style asks for a face that the family lacks, PrintMark uses the face that CSS font
matching gives: the slant that the style asks for first, then the nearest weight (so bold italic text in a family
without a bold italic face uses the italic face, and a family with only a regular face uses it for every style). A
custom family replaces a bundled family with the same
name. A font name that is neither bundled nor defined is an error (`PM0018`).

Whatever font a style uses, each character that the font lacks is drawn with the first face of a fixed fallback chain
that has it: Liberation (Sans, Serif, or Mono, as the font asks), Noto Sans, Noto Sans Math, Noto Sans Symbols, Noto
Sans Symbols 2, and Noto Emoji (Montserrat, the last stage, adds no character). A custom font therefore needs no check
marks, arrows, or emoji of its own. Only a character that no font of the chain has is replaced by a question mark and
reported (`PM0035`), unless the theme names a font for it (see *Fallback Fonts*). The same chain serves the text of
diagrams and SVG pictures, where the common names in a `font-family` list map to the Liberation families (Arial,
Helvetica, Segoe UI, Verdana, and `sans-serif` to Liberation Sans; Times New Roman, Georgia, and `serif` to Liberation
Serif; Courier New, Consolas, and `monospace` to Liberation Mono). Fonts that are installed on the machine are never
used for a family name; only `--system-fonts` lets them draw a character that no other font has (see *Option That Uses
Installed Fonts* in *Command-Line Reference*).

Face files are TrueType (`.ttf`) or CFF OpenType (`.otf`) files. Their paths are relative to the theme file and are then
looked up in the `resource-path` of the project, and they are read through the file scope (the content resolver, in the
library), so the file access policy applies. For a theme file that you give on the command line with `--theme`, the face
files are read from the folder of that theme file only (never from the `resource-path`), and the file access policy does
not apply to them; a path such as `../fonts/brand.ttf` that leaves the folder is refused as `PM0018`. Both kinds are
subset, so the PDF file embeds only the glyphs that the document shows. A few cases are reported as `PM0018`:

- A file that cannot be read, is not a font, or uses a feature that the PDF library does not support is an error. A font
  collection (`.ttc`) is not supported: use a single font file.
- A font whose license forbids embedding is an error, because a PDF file that embeds fonts needs the right to do so.
- A font whose license forbids subsetting is embedded whole, and a note gives its size, because it makes the file
  larger.

The `fonts` of the `overrides` key of a project work the same way, with the folder of the project file in place of the
folder of the theme file: a face path is looked for next to the project file, then in the `resource-path`. Even so, keep
the `fonts` of a design in a theme file, and use `overrides` for the few values that a build changes.

### Font Weights

A text style states how heavy its text is with `weight`, on the scale of the CSS `font-weight` property: a keyword or a
whole number from 100 to 900.

| Weight | Keyword | Key of `fonts` (upright, italic) |
| ------ | ------------- | ---------------------------------- |
| 100 | `thin` | `thin`, `thin-italic` |
| 200 | `extra-light` | `extra-light`, `extra-light-italic` |
| 300 | `light` | `light`, `light-italic` |
| 400 | `regular` (or `normal`) | `regular`, `italic` |
| 500 | `medium` | `medium`, `medium-italic` |
| 600 | `semi-bold` | `semi-bold`, `semi-bold-italic` |
| 700 | `bold` | `bold`, `bold-italic` |
| 800 | `extra-bold` | `extra-bold`, `extra-bold-italic` |
| 900 | `black` | `black`, `black-italic` |

Any whole number from 100 to 900 is valid, so `350` is a weight between Light and Regular. Anything else (`heavy`,
`950`, `400.5`, a quoted number, a list) is an error (`PM0012`) with the file and the line, and the style keeps the
weight that it inherits. A style that states no weight inherits it like its other keys: a custom style from the page
furniture, the contents levels from the body, and a heading from the built-in heading style (bold).

`bold: true` is the weight 700 and `bold: false` is 400; both keys keep working. A style that states both `bold` and
`weight` uses `weight`; if they disagree (`bold: true` with `weight: light`, or `bold: false` with `weight: bold`) that
is a warning (`PM0012`, an error with `--strict`) that names both keys. A theme layer that states `bold` or `weight`
replaces what a lower layer said with either key, so combining themes never creates that warning:

```yaml
# base.theme.yaml
styles:
  h1: {weight: light}
# report.theme.yaml, extends base.theme.yaml: the heading is bold, not light and bold
styles:
  h1: {bold: true}
```

A family has faces of some weights only, and PrintMark draws the face that is nearest to the weight, by the matching of
CSS Fonts Level 4: 400 looks at 500 first and then at the lighter faces, 500 looks at 400 first and then at the lighter
faces, and both then look at the heavier ones; below 400 the lighter faces come first and then the heavier ones; above
500 the heavier faces come first and then the lighter ones. Montserrat has Light (300), Regular (400), Bold (700), and
ExtraBold (800), and an italic and a bold italic. The weight 200 therefore draws Light, 500 Regular, 600 Bold, and 900
ExtraBold. Liberation Sans, Serif, and Mono and Noto Sans have a regular and a bold face (and the italics): a weight of
500 or less draws the regular face and one from 501 up the bold face. This is how this cover sets a title in Montserrat
ExtraBold and its subtitle in Montserrat Light, with no font file and no `fonts` entry:

```yaml
styles:
  cover-title: {font: Montserrat, size: 30, weight: extra-bold, color: "#FFFFFF", line-height: 1.15}
  cover-sub: {font: Montserrat, size: 14, weight: light, color: "#E6E9EE", line-height: 1.3}
page-templates:
  cover:
    margins: 0
    header: none
    footer: none
    layers:
      - {id: backdrop, kind: rect, fill: "#0B1020", box: {inset: 0}}
      - id: title
        kind: text
        box: {left: 70, right: 70, top: 235}
        text:
          - {style: cover-title, text: "{title}", align: left}
          - {style: cover-sub, text: "{subtitle}", align: left}
```

The `splash-cover` sample in the `samples` folder is a full cover of this kind over a picture.

The text that is derived from another keeps the weight in these ways:

- Strong text (`**text**`), a bold table header (`header-bold`), a caption label (`label-bold`), the number of a
  footnote (`bold` of `footnotes.reference`), a definition term, and a level 1 entry of the contents use at least 700
  and never a lighter weight than the text around them: the strong word of a Light paragraph is Bold, and one in an
  ExtraBold heading stays ExtraBold.
- Emphasis keeps the weight and turns the text italic.
- Inline code takes the class of the weight of the text around it, 400 below 600 and 700 from 600, so that the code
  font is never asked for a weight that it lacks.
- A table and a caption have a regular weight of their own unless they state a `weight`, and the markers of a list
  follow the weight of the body.

A `fonts` family gets a file for every weight that you have, with the keys of the table above:

```yaml
fonts:
  Brand:
    regular: fonts/Brand-Regular.otf
    light: fonts/Brand-Light.otf
    light-italic: fonts/Brand-LightItalic.otf
    extra-bold: fonts/Brand-ExtraBold.otf
styles:
  body: {font: Brand, weight: light}
  h1: {font: Brand, weight: extra-bold}
```

The key decides the weight and slant of its file, whatever the font file says about itself, and a request is met by the
nearest face of the family, so a family needs files only for the weights that it uses. The paths are read like those of
the four basic faces. In the text of SVG pictures that PrintMark draws as vector graphics, `font-weight` (a number from
1 to 1000, or `normal`, `bold`, `bolder`, and `lighter`) chooses the face in the same way (the nearest face of the
family, as CSS defines, so a `font-weight="300"` in Montserrat text is drawn in Light and a `font-weight="600"` in
Liberation Sans in Bold), and a weight that the family lacks is never reported.

Changes in behavior from this version, for a document that was written before it:

- A custom family that has only some of its faces now resolves a missing face by CSS Fonts Level 4: the slant that the
  style asks for first, then the nearest weight (see above), instead of the older fallback among the four basic
  faces, so such text can be drawn in a different face than before.
- A numeric SVG `font-weight` from 501 to 599 now draws the bold face in a family that has a regular and a bold face
  only (Liberation Sans, Noto Sans); it drew the Regular face before.
- The markers of a list now follow the weight of the body, which shows only when the body is `bold: true` (the markers
  were regular before).

When a style of the theme asks for a face that the family does not have (Light in Liberation Sans, a Light italic in
Montserrat, bold text in a `fonts` family that declares only a regular face), the nearest face is
drawn and PrintMark reports it once for each family, weight, and slant as `PM0052`: a warning, and an error with
`--strict`. The message names the theme file, the style, and the key that asked, and the tool prints the line of the key
in front of the code. For example, "The font 'Noto Sans' has no Light face; its Regular face is used instead (theme
'brand.theme.yaml', style 'body', key 'weight')." Choose a weight
that the family has, or declare the face under `fonts` (the same file may be named for several weights). Emphasis in a
Light Montserrat paragraph asks for a Light italic, which Montserrat does not have, so it is reported once (for the
emphasized text of the `body` style) and drawn in the Italic face. Only theme styles are reported: the text in pictures
(an SVG file, a diagram, a chart, or math) is drawn with the nearest face as CSS defines, in any weight, with no message
and no error in a strict build. See *Diagnostics*.

### Fallback Fonts

The bundled fonts have no CJK ideographs, kana, or Hangul. A theme can supply a font for them and put it at the end of
the fallback chain with `fallback-fonts` of `typography`, so that only the characters that nothing else has are drawn
with it and the Latin text keeps the font of its style:

```yaml
fonts:
  Cjk:
    regular: fonts/NotoSansJP-Regular.ttf
typography:
  fallback-fonts: [Cjk]
```

The value is a list of names of families that the theme defines under `fonts`, one name, or `none` (which clears a list
that a lower theme layer set). The chain for a character is: the font of the style, the bundled fonts, the fallback
fonts in the order of the list (the first one that has the character draws it), the installed fonts when you chose
`--system-fonts`, and then a question mark with `PM0035`. The font files are read through the same file access as every
other font of the theme, so the PDF file is the same on every machine and on every build, a CI build or a release build
needs no installed font, and `--strict` passes. The fonts work everywhere text is drawn: body text, headings, tables,
captions, headers and footers, mathematics, and the text of diagrams and SVG pictures that are drawn as vector
graphics. Only the glyphs that the document draws are embedded, so a large font adds only those glyphs. A bold or italic
request uses the matching face of the family when the theme defines it, else the regular face.

A name that the theme does not define under `fonts` is an error that names the key and the name, and a font file that
cannot be read or used is `PM0018`; in both cases the characters stay question marks and are reported as `PM0035`. Use a
font whose license allows embedding in a PDF file (a font that forbids it is `PM0018`); Noto Sans JP, for example, is
licensed under the SIL Open Font License.

A program that compiles in process and has no theme folder gives the bytes of a font in `CompileOptions.FallbackFonts`
instead (a `FontSource`). Those fonts come after the fonts of the theme, are never read through the content scope, and
cannot be selected by name; see *Fallback Fonts from the Host* in *Library Usage*.

## Constants

The `constants` key holds fixed texts that belong to the theme, not to a document: the identity of a document template,
a company name, a legal line. A field reads a constant as `{theme.name}`:

```yaml
constants:
  template-pn: OI-TPL-2207
  template-rev: D
  company:
    name: Orchid Instruments
    legal: "Confidential, all rights reserved"
page-templates:
  default:
    footer:
      all: {left: "Template: {theme.template-pn} Rev {theme.template-rev}", right: "Page {page} of {pages}"}
```

The constant `name` under `company` is read as `{theme.company.name}`. Fields in headers, footers, the `text`, `when`,
and `src` of layers, the `text` of a watermark, the `empty` text of a signature group, and the `output` of a project
read constants; *Metadata and Fields* lists the places. This is how a theme carries the identity of a template, such as
its part number and revision, while the metadata of each document carries the identity of the document.

- A value is a text. A number is kept as it is written, so `10028191` and `1.0` stay as they are.
- A map nests, and a list is numbered, as the keys of metadata are: `template: {pn: X}` is read as
  `{theme.template.pn}`, and the first item of `legal: [A, B]` is `{theme.legal.0}`. A name that is a map or a list is
  not a value itself, so `{theme.template}` has none.
- The plain word `none` is a deliberately empty constant, and `constants: none` removes the constants of the layers
  below.
- A name uses letters, digits, `-`, and `_`, and starts with a letter or a digit. A bad name, or `constants` that is not
  a map, is an error (`PM0012`) with the file and line, and the entry is left out.
- A value is inserted as written. It is not expanded again, so a `{` or `}` in it is plain text and a constant cannot
  refer to another one. The rules of a field still apply around it: `{{` and `}}` are literal braces, and
  `{theme.subtitle|-}` prints a hyphen when the constant is missing or empty.

Constants are layered like the rest of the theme: a project theme file (with the files that it extends), then the
`--theme` files of the command line, then the `overrides` of the project, each over the one before. Maps merge by key,
so a later layer changes one constant and keeps the others. The `overrides` of a project may change a constant for one
build, though a template identity such as a part number is normally not changed that way. The metadata of a document
never changes a constant: not its front matter, a metadata file, the `metadata` of a project, `--meta`, nor an imported
Pandoc document, so a document cannot alter the identity that its template states.

A constant that is not defined expands to nothing and is reported (`PM0015`) as a note, or as a warning with
`--strict`, unless the field has a default.

## Typography

| Key | Meaning |
| ------------ | ----------------------------------------------------------------------------------------- |
| `kerning` | `true` (the default) applies the kerning pairs of the font when measuring and drawing |
| `justify` | `true` stretches the lines of the body text to the full width; default `false`; also `--justify` |
| `widows` | The fewest lines of a paragraph that may stand alone at the top of a page, 1 to 10; default 2 |
| `orphans` | The fewest lines of a paragraph that may stand alone at the bottom of a page, 1 to 10; default 2 |
| `script-scale` | The size of superscripts and subscripts, as a multiple of the text around; 0.3 to 1, default 0.7 |
| `superscript-rise` | How far a superscript is raised, as a multiple of the size around it; 0 to 1, default 0.35 |
| `subscript-drop` | How far a subscript is lowered, as a multiple of the size around it; 0 to 1, default 0.15 |
| `break-tokens` | `true` lets a word wider than a line break at natural points; default `false`; see *Tables* |
| `fallback-fonts` | Theme fonts (names under `fonts`, or `none`) for characters no bundled font has; see below |

With `justify` the lines of a paragraph reach both margins, and the space between the words grows to make them. The
figure sets one paragraph both ways:

![One paragraph twice: with a ragged right edge, and with lines that all end at the right margin](gallery-justify.png)

## Heading Numbers

```yaml
heading-numbers: {enabled: true, format: "{1}.{2}.{3}", depth: 3}
```

`enabled` turns the numbers on, which the `heading-numbers` key of a project and `--number-headings` do as well.
`format` is the pattern of the number of the deepest level, where `{1}` to `{6}` are the counters of the levels. The
number of a heading of level `n` is the pattern up to `{n}`, so a level-2 heading in `{1}.{2}.{3}` is `2.1`. The default
pattern is `{1}.{2}.{3}.{4}.{5}.{6}`. Pattern text between the counters, such as the dots, is yours to change: `{1}-{2}`
gives `2-1`. `depth` is the deepest level that is numbered, 1 to 6; deeper headings have no number. The headings of a
part with `numbered: false` have no numbers.

`gap` is the distance from the start of the number to the start of the title. Without it a heading is its number, one
space, and its title. With `gap: 30` the number stands at the left edge and the title starts 30 points from it, and the
lines of a long title start in that column (a hanging indent). `gap` is one length, or a list of one to six lengths, one
for each level of the outline (the last one serves the deeper levels), each from 0 to 200 points in an absolute unit:

```yaml
heading-numbers: {enabled: true, depth: 3, gap: [28, 36, 44]}
```

The figure compares the same headings without numbers, with the default dotted numbers, and with another separator and
a gap for each level:

![Three lists of the same headings: without numbers, numbered 1, 1.1, and 1.1.1 with one space after the number, and
numbered 1, 1-1, and 1-1-1 with the titles lined up one column after the number](gallery-heading-numbers.png){width=90%}

A gap never brings the title closer than the number and one space need, so a long number such as `1.10.3` pushes the
title instead of running into it. The level is the depth in the outline (the first heading of a document is level 1
whatever its written level). The number and the title are still read as one heading ("1.1 Title") by a screen reader
and by a search, and the bookmarks are unchanged. The gap applies to the headings of the text; the table of contents
has its own key, `number-gap`, see *Links, Contents, and Bookmarks*. A gap of a percentage or in `em`, below 0 or above
200 points, an empty list, or a list of more than six is an error (`PM0012`) with the file and the line.

`suffix` is text that is printed after the number of a level. The text after `{1}` in `format` is the separator before
the next level, so it cannot end the number of level 1; `suffix` can. It is a list with one entry for each level (an
empty entry is quoted), and the entry of a level is printed after the number of that level only:

```yaml
heading-numbers: {enabled: true, depth: 3, format: "{1}.{2}.{3}", suffix: [".", "", ""]}
```

This gives the numbers `1.`, `1.1`, and `1.1.1`: the point of level 1 is not put before the next number. A list that is
shorter than `depth` gives no suffix to the missing levels, so `["", "", ")"]` ends only the numbers of level 3 and an
empty list is the same as no `suffix`. The suffix is printed in the heading, in the entry of the table of contents, and
in the bookmark, which show the heading as it is printed ("1. Introduction"). A reference to a section shows the bare
number ("Section 1"), so that no punctuation is doubled in running text. The number of an appendix takes the suffix of
its level too ("Appendix A.", "A.1"), and the fields `{section}` and `{section-number}` of a running header show the
number as the heading prints it. The key belongs to a theme: the `heading-numbers` of a project has `enabled` and
`depth` only. A `suffix` that is not a list of at most six texts, or that has an entry that is not text, is an error
(`PM0012`) with the file and the line, and the key is ignored.

### Appendices

Appendices are lettered instead of numbered. A part with `appendix: true`, or a level-1 heading that ends in
`{.appendix}` (and the rest of the part after it), numbers its headings A, B, C, then A.1, A.1.1, and so on, and the
level-1 heading starts with a prefix, "Appendix A". The `appendix` key of `heading-numbers` sets the prefix and the
style of the letters:

```yaml
heading-numbers:
  enabled: true
  format: "{1}.{2}.{3}"
  appendix: {prefix: "Appendix ", style: upper-alpha}
```

`prefix` is the text before the letter of a level-1 appendix heading; the default is `Appendix ` (with the space) and an
empty text leaves the letter alone. `style` is `upper-alpha` (A to Z, then AA; the default), `lower-alpha`, or `decimal`
(1, 2, 3, a series of its own). The sub-levels have no prefix: they follow `format` with the letter in the place of the
first counter, so `{1}-{2}` gives `A-1`, and `depth` limits them like the numbers of the body. A style other than
these three is an error (`PM0012`), and an unknown key is `PM0013`. See *Links, Contents, and Bookmarks* for how the
contents and the bookmarks follow.

## Styles

The `styles` key holds one entry for every kind of block, and as many named styles of your own as you want. A style that
a document does not use costs nothing.

### Text Styles

Every style that sets text accepts these keys:

| Key | Meaning |
| --------------- | -------------------------------------------------------------------------------------- |
| `font` | A bundled family or a family of `fonts` |
| `size` | The size in points, 1 to 400 |
| `color` | `#RRGGBB` or `$name` |
| `line-height` | The distance between baselines as a multiple of the size, 0.5 to 5 |
| `weight` | A weight keyword (`thin` to `black`) or a whole number from 100 to 900, see *Font Weights* |
| `bold`, `italic` | `true` or `false`; `bold: true` is the weight 700 and `bold: false` is 400 |

A style for a block of text, which is the body, the headings `h1` to `h6`, the table of contents styles, and any named
style, adds:

| Key | Meaning |
| ----------------- | ---------------------------------------------------------------------------------------- |
| `space-before` | The space above the block in points, 0 to 1000; it collapses with the space below the block before |
| `space-after` | The space below the block in points |
| `align` | `left`, `center`, `right`, or `justify` |
| `keep-with-next` | `true` keeps the block on the page of the block after it; headings do by default |
| `keep-space-at-top` | `true` keeps `space-before` at the top of a page (else dropped there); default `false` |
| `start` | For a heading style: `any`, `next` (a new page), `recto`, or `verso` (a new right-hand or left-hand page) |
| `text-transform` | `none` (the default), `uppercase`, or `lowercase`: the letters are capitals or lower case |
| `font-variant` | `normal` (the default) or `small-caps`: the lower case letters are drawn as smaller capitals |
| `small-caps-size` | The size of those capitals: `50%` to `100%` (or `0.5em` to `1em`) of the size; default `80%` |
| `letter-spacing` | Extra space after every character: points, or a length such as `0.2mm` or `0.08em`; default `0` |

A heading style with `start: next` makes every heading of that level start a page, which is how a book gets a page per
chapter. `start: recto` starts it on a right-hand page, and PrintMark inserts a blank page when needed.

The space above a block is dropped when the block is the first on a page, where it would only waste room (that is also
the case for the first heading of a part that starts a page). `keep-space-at-top: true` keeps the `space-before` of the
block there, so a chapter title stands at the same distance from the top of the page whether the chapter starts the page
or follows other text, and `valign` of a page template and the test of whether a block fits the page count the space. It
applies to the first line of the block only (a paragraph that continues from the page before is not moved), and the
title of the contents takes the value of `h1` unless it states its own. The key is accepted by the same styles as
`keep-with-next`, and not by `caption` (an unknown key, `PM0013`). A value that is not `true` or `false` is an error
(`PM0012`).

```yaml
styles:
  h1: {space-before: 36, start: next, keep-space-at-top: true}
```

`letter-spacing` adds the same space after every character of the text (spaces included; negative values set the text
tighter), which is how titles and labels are tracked. It is part of the width of the text: lines are broken, justified,
centered, and cut to fit with the spacing included, so spaced text never runs past a margin or out of a cell. The text
that a screen reader or a search finds is not changed. A spacing in `em` is that multiple of the size of the style that
states it and is converted when the style is read, so an `h1` of 24 points with `0.1em` has 2.4 points; a style that
follows another (the contents levels, the `table`, and the `caption`) takes its spacing, in points, unless it states its
own. The key is accepted by the same styles as `text-transform` (the body, headings, contents, `furn`, custom styles,
`table`, and `caption`); it is not accepted by `code`, `quote`, `list`, `rule`, `link`, and `inline-code` (an unknown
key, `PM0013`), because code must keep the grid of its columns. A very wide spacing can make some readers insert spaces
when they extract the text, so keep it small for body text. A value that is a percentage, not a length, or outside -5 to
50 points is an error (`PM0012`) with the file and the line.

The `table` and `caption` styles accept `text-transform` too, and so do the text styles of the page furniture (`furn`)
and of the text layers, which means the text of headers, footers, and layers. The change is made to the letters of the
text before the lines are measured and broken, so capitals that are wider than lower case never run past the margin,
and the text that is drawn is also the text that a screen reader or a search finds, and that the structure of the PDF
file holds. It is made after fields such as `{title}` are expanded. It does not change the numbers of headings, the page
labels of the contents entries and of the PDF file, the markers of lists, the data of the signers of a signatories part,
the outline (bookmarks), or the file properties, and the code, quote, list, rule, and link styles do not accept the key
(it is reported as an unknown key, `PM0013`): code must never be altered. A code span in a paragraph follows the
paragraph, because it is text of the paragraph, and a code block is never changed. A style that is based on another (the
table of contents title is based on `h1`, the entries on `body`, and the `table` and `caption` styles that state no
transform follow `body`) takes its transform unless it states its own; a custom style that states no transform has none.
The column headers of the signatories table and the cells of the revision history follow the `table` style; the names
and other data of the signers are not changed.

```yaml
styles:
  h1: {text-transform: uppercase}
  toc-1: {text-transform: uppercase}
  furn: {text-transform: uppercase}
```

A word other than `none`, `uppercase`, and `lowercase` is an error (`PM0012`) with the file and the line.

### Small Capitals

`font-variant: small-caps` draws every lower case letter of the text as a capital that is smaller than the real
capitals, the way a typeset title or a contents level is often set. `small-caps-size` is the size of those capitals as a
share of the size of the text: `50%` to `100%`, or `0.5em` to `1em` (the same share), and `80%` when the style states
none. A size in points is an error (`PM0012`), because text of a style has no one size to compare it with; so is a word
other than `normal` and `small-caps` for `font-variant`, with the file and the line.

```yaml
styles:
  h3: {font-variant: small-caps, small-caps-size: 75%}
  toc-2: {font-variant: small-caps}
  spans:
    term: {font-variant: small-caps, small-caps-size: 85%}
```

The figure sets one heading four ways: as it is, with the default size of the small capitals, with a smaller size, and
as real capitals, which `text-transform: uppercase` makes of every letter:

![A heading in four forms: lower case letters, small capitals at 80% of the size, small capitals at 65%, and capitals
of the full size](gallery-small-caps.png){width=90%}

Only the lower case letters change: capitals, digits, spaces, punctuation, and any letter that has no capital of a
single character or whose capital the font cannot show (the German `ß`, for example) are drawn at the full size. A
`text-transform` is applied first, so `uppercase` leaves nothing for small capitals to change. The letter spacing of the
style applies to every character, and an underline, a strike-through, a link, or a panel behind the text follows each
run of one size. The capitals are measured at the size that they are drawn at, so lines break, justify, center, and cut
to fit by what is drawn, and the capitals of one word stay together on a line. The kerning between a capital and a
smaller capital is not applied. As for `text-transform`, the text that a reader or a search extracts is the capitals,
and the words of the document in the structure and the outline are not changed.

The key pair is accepted by the same styles as `text-transform`: the body, the headings `h1` to `h6`, `toc-title`, the
contents levels `toc-1` to `toc-6`, custom styles (the furniture style `furn` among them, which also sets the text of
headers, footers, and text layers), `table`, and `caption`, and by every class of `styles.spans`, where
`font-variant: normal` clears small capitals that the surrounding text has. A style that follows another (the contents
levels and the title of the contents, the `table`, and the `caption`) takes the variant and the size of the style that
it follows unless it states its own; a custom style that states none has none. It does not apply to code, quotes, lists,
rules, links, and inline code, which do not accept the keys (an unknown key, `PM0013`): a code span in a paragraph
follows the paragraph, because it is text of the paragraph, and a code block is never changed. The numbers of headings
and contents entries, the page labels, the leader, and the markers of lists are not small capitals.

### The Built-in Styles

| Style | Applies to | Built-in values |
| ------------------- | ------------------------------------- | ------------------------------------------------ |
| `body` | Paragraphs, and the text of lists and quotes | Liberation Sans 11 pt, line height 1.45, 8 pt after |
| `h1` to `h6` | Headings | Bold, 26, 21, 17, 14, 12, and 11 pt |
| `code` | Code blocks, and the font of code spans | Liberation Mono 10 pt, panel `#F3F4F6`, padding 6 |
| `quote` | Block quotations | Bar 3 pt, indent 18 pt, text color `#3F4752` |
| `list` | Bulleted and numbered lists | Indent 20 pt, three bullet levels, body line height, boxes ☐ and ☑ |
| `definitions` | Definition lists | Bold terms, definitions indented 24 pt |
| `rule` | Horizontal rules | 0.75 pt, color `#C9CED6` |
| `link` | Links | Color `#0B57D0`, underlined |
| `table` | Tables | See below |
| `caption` | Captions of tables, figures, and listings | 9.5 pt, color `#3F4752` |
| `figure` | Figures | Centered, caption below, at most 80% of the content height |
| `admonitions` | Boxes made with `:::` | `note`, `tip`, `important`, `warning`, `caution` |
| `spans` | Character styles, one for each class | None, see *Character Styles* |
| `furn` | The text of headers and footers | Liberation Sans 9 pt, color `#4B5563` |
| `toc-title`, `toc-1` to `toc-6` | The table of contents | See *Links, Contents, and Bookmarks* |
| `revisions-title`, `signatories-title` | The titles of those parts | Those of `h1`, see below |
| `list-title` | The titles of the lists | Those of `toc-title`, see below |

The `toc-1` to `toc-6` styles also take `indent`, the offset of the entries of that level from the left edge in points
(0 to 400); the connector and the page labels of the contents are keys of `navigation.toc`.

### The Title of a Generated Part

The title of a revision history, of a signatories part, and of a list of figures or tables is a level-1 heading, and
until a theme says otherwise it is drawn like one: with `h1` (the contents title has `toc-title`, and the lists use the
same style). Five more styles give these titles a look of their own, so that a house style can center the title of the
revision history while the chapters stay left and colored. Each takes the keys of a block style (see above), and a theme
states only what differs, because a style starts from the style it falls back to:

| Style | Title of | Starts from, and applies when the theme sets nothing |
| --- | --- | --- |
| `revisions-title` | A `revisions` part | `h1` |
| `signatories-title` | A `signatories` part | `h1` |
| `list-title` | A `list-of-figures` and a `list-of-tables` part | `toc-title` |
| `list-of-figures-title` | A `list-of-figures` part | `list-title` |
| `list-of-tables-title` | A `list-of-tables` part | `list-title` |

The chain of a list title is its own style, then `list-title`, then `toc-title`, then the `h1`-based contents title. The
lists have always been drawn with the style of the contents title, so a theme that sets only `toc-title` still styles
its lists with it, and a theme that sets none of the five styles gives the same file as before.

```yaml
styles:
  h1: {size: 20, color: "#0858A8", align: left}
  toc-title: {size: 14, bold: true, align: center}
  revisions-title: {align: center, bold: true, color: "#000000"}
  list-of-tables-title: {size: 11, align: left}
```

With this theme the chapters are left and blue, the contents title is centered, and the title of the revision history is
centered, bold, and black at 20 points (from `h1`). Only the look changes: the title stays a level-1 heading, so its tag
in the PDF file, its bookmark, and its entry in the contents are the same as before. The styles can also be set in the
`styles` of a page template.

The built-in palette is `ink` `#1F2328`, `muted` `#3F4752`, `running` `#4B5563`, `link` `#0B57D0`, `panel` `#F3F4F6`,
`hairline` `#C9CED6`, and `bar` `#9CA3AF`. All text colors keep a contrast of at least 4.5 to 1 against white paper.

### Code, Quotes, Lists, Rules, and Links

```yaml
styles:
  code:
    font: Liberation Mono
    size: 9
    background: "#F3F4F6"
    padding: 6
    highlight: "#FFF3B8"
    line-number-color: "#5F6672"
    number: true
    label: "Listing {n}: "
    tokens: {keyword: "#B3262E", type: "#6639BA", string: "#0A3069", comment: "#57606A"}
  quote: {color: "#3F4752", bar-color: "#9CA3AF", bar-width: 3, indent: 18}
  list: {indent: 20, bullets: ["\u2022", "\u25E6", "\u25AA"], item-spacing: 2, loose-item-spacing: 8, line-height: 1.3, task-checked: "\u2611"}
  definitions: {indent: 24, term-gap: 2, item-spacing: 8, term: {bold: true}}
  rule: {color: "#C9CED6", thickness: 0.75, space-before: 10, space-after: 14}
  link: {color: "#0B57D0", underline: true}
  inline-code: {size: 9.5, color: "#1F4D2B", background: "#EDF3EE"}
```

| Style | Keys beyond the text keys |
| ----------- | ---------------------------------------------------------------------------------------------- |
| `code` | `background`, `padding`, spacing, `tokens`, `highlight`, `line-number-color`, `number`, `label` |
| `quote` | `color`, `bar-color`, `bar-width`, `indent`, `space-before`, `space-after` |
| `list` | `indent`, `bullets`, `item-spacing`, `loose-item-spacing`, spacing, `line-height`, task keys |
| `definitions` | `term` (text keys), `indent`, `term-gap`, `item-spacing`, `space-before`, `space-after` |
| `rule` | `color`, `thickness`, `space-before`, `space-after` |
| `link` | `color`, `underline` |
| `inline-code` | `font`, `size`, `scale`, `color`, `background`, `break-tokens` |

The `tokens` of `code` give the colors of the kinds of token that the highlighter finds: `keyword`, `type`, `string`,
`comment`, `number`, `preprocessor`, `property`, `tag`, `variable`, and `punctuation`. A kind with no color uses the
color of the code text. The defaults are chosen to be readable on the light panel. `highlight` is the background of
lines that a fence highlights, `line-number-color` is the color of line numbers, and `number` and `label` control the
numbered captions of listings; `{n}` is the number. The `bullets` list gives the marker of each nesting level, and a
deeper level starts the list again.

`line-height` of `list` is the distance between baselines of the paragraphs of the items, as a multiple of their size
(0.5 to 5); without it the paragraphs of a list have the line height of the body. The marker of an item stands on the
baseline of its first line, and the space between items stays `item-spacing` and `loose-item-spacing`.

The items of a task list (`- [ ]` and `- [x]`) show `task-unchecked` (`☐` by default) or `task-checked` (`☑`) in place
of the bullet, in `task-color` (the text color by default); the box is drawn with the fallback fonts. `definitions`
styles a definition list: `term` holds the text keys of the terms (`font`, `size`, `color`, `line-height`, `bold`,
`italic`, `letter-spacing`, `text-transform`, `font-variant`, `small-caps-size`), which start from the body text in
bold; `indent` (0 to 200, default 24) is how far the definitions are indented, `term-gap` (default 2) is the space
between a term and its definition, `item-spacing` (default 8) is the space between entries, and `space-before` and
`space-after` (default 0 and 8) surround an outermost list.

`inline-code` styles the code that is written inside a line of text, with backticks. `break-tokens` (`true` by default)
lets an identifier or a path that is wider than a line break at your break hints first (`<wbr>`, a zero-width space,
`&shy;`, see *Break Hints* in the Markdown chapter; they work with either value), then after `_ . / \ - :` and at
camelCase boundaries (never between a hyphen and a digit), then, for a span of 20 characters or fewer, at all its
natural points, and anywhere when a piece is still too wide, each only as far as the word needs; `false` breaks such a
word only between characters (after your
hints), or after the hyphens of a word of more than 20 characters (the standard Unicode UAX #14 wrap, never before a
digit, which the setting does not switch off). A code span of 20 characters or fewer is not broken at any separator
while it fits a line. In a backtick code span `<wbr>` and `&shy;` stay literal; use the element `<code>` or
type the characters U+200B and U+00AD to break there. Without the style a code span is in the font of `code` at 0.9
times the size of the text around it, in the color of that text, with no panel. `font` is a family (the family of `code`
when not written), `color` is the color of the code, and `background` is the color of the panel behind it (`none` for no
panel; the panel is painted behind the code spans of the Markdown text, and `none` leaves the text around the code with
the panel it has). `size` sets the size in points (1 to 400) whatever the size of the text around it, so a code span in
a heading or in a small note keeps one size; `scale` (0.3 to 3) keeps the code a multiple of the size of the text around
it, as the default does. A style can state `size` or `scale`, not both (`PM0012`). The line height of the line is still
that of the paragraph or heading, so a code span that is larger than the text around it needs a paragraph with room.

### Tables

```yaml
styles:
  table:
    size: 9
    line-height: 1.25
    header-fill: $accent
    header-color: "#FFFFFF"
    header-bold: true
    header-align: center
    stripe-fill: "#EAF0F7"
    borders: horizontal
    border-color: "#B8C4D4"
    header-rule-width: 0
    padding: [3.5, 5]
    caption: above
    space-before: 4
    space-after: 12
```

| Key | Meaning | Built-in value |
| ------------------------- | --------------------------------------------------------------- | ------------------ |
| text keys | The text of the cells | 9.5 pt, line height 1.3 |
| `header-fill` | The fill of the header cells; `none` for no fill | `#E8ECF1` |
| `header-color` | The color of the header text | The text color |
| `header-bold` | Whether the header text is bold | `true` |
| `header-size` | The size of the header text | The cell size |
| `header-align` | `left`, `center`, or `right` for every header cell | Follows its column |
| `align` | `left`, `center`, or `right` for columns without an alignment | `left` |
| `stripe-fill` | The fill of every second body row; `none` for none | `#F6F7F9` |
| `stripe-start` | `even` shades the second, fourth, ... body row; `odd` the first, third, ... | `even` |
| `borders` | `horizontal`, `grid`, `box`, `vertical`, or `none` | `horizontal` |
| `border-color` | The color of the lines between cells | `#C9CED6` |
| `border-width` | The width of those lines in points | 0.5 |
| `outer-border-width` | The width of the outer lines of the table | 0.75 |
| `outer-border-color` | The color of the frame (top, bottom, and sides) | `border-color` |
| `header-rule-width` | The width of the line under the header; 0 for none | 1.0 |
| `header-rule-color` | The color of that line | `#1F2328` |
| `valign` | Where the text of every cell sits in the height of its row: `top`, `middle`, or `bottom` | `top` |
| `padding` | One number, two (vertical and horizontal), or four (top, right, bottom, left), in points | 3 and 5 |
| `width` | `full` fills the width, `auto` fits the content, `80%` is that share of the content width | `full` |
| `space-before`, `space-after` | The space around the table | 8 and 12 |
| `repeat-header` | Repeats the header on every page that continues the table | `true` |
| `break-tokens` | Lets long words in cells break down a ladder; short ids such as `REQ-001` break last | `true` |
| `caption` | `above` or `below` | `above` |
| `number` | Whether table captions are numbered | `true` |
| `label` | The label before the number; `{n}` is the number | `Table {n}: ` |
| `text-transform` | `none`, `uppercase`, or `lowercase` for the text of the cells | `none` |
| `font-variant` | `normal` or `small-caps` for the text of the cells (see *Small Capitals*) | `normal` |
| `small-caps-size` | The size of the small capitals, `50%` to `100%` of the cell size | `80%` |

`header-align` and `align` let a theme align the cells of every table, so that a house style does not need an alignment
marker in each column of each document. A column that the Markdown aligns (`:---`, `---:`, `:---:`, and the alignment
that a Pandoc table takes from its dashes) keeps that alignment in its data cells, an explicit `:---` (left) included.
The data cells of every other column take `align`, and are left when the theme does not set it. `header-align` aligns
every header cell, including the header of a column that the Markdown aligns; a header cell without `header-align`
follows the data cells of its column. So `header-align: center` with the Markdown above centers every header over data
that stays where the column puts it, and `align: right` right aligns the header and the cells of the columns without a
marker. Both keys apply to the revision history and the signer table, where the `align` of a column (see *Signatories,
Revisions, and Attachments*) counts like a Markdown marker: a column that states it keeps it, and a column without one
takes `align`. Wrapped text is aligned line by line. A word other than `left`, `center`, or `right` (such as `justify`)
is a project file problem (`PM0012`). A theme that sets neither key lays out every table as before.

`break-tokens` decides what a word that is wider than its column does. `true` goes down a ladder, each word only as far
as it needs: the word stays whole while it fits; then it breaks at the hints that you wrote (`<wbr>`, a zero-width
space, or `&shy;`, which draws a hyphen only where the line breaks); then at its natural points (after `_ . / \ - :` and
at camelCase boundaries, never between a hyphen and a digit); then, only when the table is still too narrow, a short id
such as `SYS_REQ-001` breaks at all its natural points (it stays whole at every separator until then); and last the word
breaks between characters, with the report `PM0027`. `false` skips the natural points and the points of short ids (a
word that is too wide breaks between characters, so text never overflows, but your hints still work) and keeps the
standard Unicode (UAX #14) wrap after a hyphen: a hyphenated word of more than 20 characters wraps after each hyphen, as
ordinary text does, never before a digit; the setting switches off the extra rules of PrintMark, not the standard line
breaking. A word that wraps at a hyphen, an en dash, or an em dash is still one word when the text is extracted or
copied: no space is added at the break. A word of 20 characters or fewer, such as the requirement id `REQ-001` or
`SYS_REQ-001`, is not broken at any separator while the table allows it, and its column is at least as wide as the word
wherever the table allows it, also when the dashes of a pipe table give the column less. A word of more than 70
characters needs only its widest piece between natural points, and a separator row without distinct dash counts asks
for no ratio, so the content decides the column widths. When the table cannot give
every column even that, the columns give up width rung by rung, and below the width of one character per line the widest
columns are cut first. A table with so many columns that not even one character per line fits in each is laid out with
smaller text and reported (`PM0027`, "text is scaled"); use a landscape part or fewer columns. The same switch of the
`typography` style does this for ordinary text, where the default is `false`.

`horizontal` draws the outer top and bottom lines, a line between rows, and the header rule, and no vertical lines.
`grid` boxes every cell, `box` draws a frame around the whole table, `vertical` draws the frame and a line between every
two columns (but not across a cell that spans them) with no line between the rows, and `none` draws no lines. The
line under the header and the outer top and bottom lines stay in every mode but `none`.

The figure compares the first five rows of one table (only its first two columns) in three border modes and with a
colored header and stripes:

![Four tables: no lines between the rows, thin lines between the rows, a line around every cell, and a green header with
light green stripes and no lines](gallery-table-borders.png)

A table with `padding: [4, 8, 6, 6]` has 4 points above the text, 8 on its right, 6 below, and 6 on its left; one number
is used on every side, and two numbers are the vertical and the horizontal padding. With `valign: middle` or `bottom`, a
cell with fewer lines than the tallest cell of its row sits lower: the text moves down by half or all of the missing
lines (the header cells follow the same key). `width` with a percentage makes a table that share of the width of the
content, left aligned, with its columns filling that width; `100%` is the same as `full`. A signatory table (see
*Signatories, Revisions, and Attachments*) uses the sides of the padding and the frame color of this style as well, but
it always fills the width, has no stripes, and keeps its text at the top; `valign`, `stripe-start`, and a percentage
`width` apply to the tables of your text. A wrong value (a padding of three numbers, a width of 120%, an unknown border
mode) is an error with the file and line.

```yaml
styles:
  table:
    borders: vertical
    border-color: "#B9C7B0"
    outer-border-color: "#2F6B3A"
    outer-border-width: 1
    stripe-fill: "#EEF3EA"
    stripe-start: odd
    valign: middle
    padding: [4, 8, 6, 6]
    width: 96%
```

### Captions and Figures

```yaml
styles:
  caption: {size: 9, color: "#52606D", space-before: 6, space-after: 4, label-bold: true}
  figure: {align: center, caption: below, max-height: 70%, space-before: 6, space-after: 10, dpi: 300}
```

The `caption` style takes the text keys, `space-before`, `space-after`, `align`, and `label-bold`, which makes the label
and number ("Table 1: ") bold. Unless the style gives `align`, a figure caption follows the alignment of the figure and
a table caption is left aligned. The `figure` style takes:

| Key | Meaning | Built-in value |
| ------------------- | -------------------------------------------------------------------- | ------------ |
| `align` | `left`, `center`, or `right` for a picture narrower than the content | `center` |
| `max-height` | The tallest a picture may be: a length above zero, or at most 100% of the content height | `80%` |
| `caption` | `above` or `below` | `below` |
| `number` | Whether figure captions are numbered | `true` |
| `label` | The label before the number | `Figure {n}: ` |
| `space-before`, `space-after` | The space around the figure | 8 and 12 |
| `dpi` | The resolution of a picture drawn as pixels (a diagram or SVG that cannot be vector), 36 to 1200 | 300 |
| `max-pixel-width` | The most pixels across for such a picture, 64 to 8192 | 3600 |

A PDF page, a slide, or a Visio page can set its own resolution with `dpi=` after the picture, see *Picture Options* in
*Writing Markdown*; the `dpi` of the style is used for the others.

The place of the caption is a key of the style of each kind, so a table and a figure can differ. The figure shows one
table and one picture with their captions on the two sides:

![Two copies of a table followed by a picture: the first with the table caption above the table and the figure caption
below the picture, the second with the captions on the opposite sides](gallery-caption-placement.png)

### Admonitions

```yaml
styles:
  admonitions:
    note: {bar: $accent, title-color: $accent}
    risk: {fill: "#FEF2F2", border: "#FECACA", bar: "#DC2626", title: Risk, title-color: "#991B1B"}
```

An entry is named for the kind that a document writes after `:::`, and has `fill`, `border`, `bar`, `title`, and
`title-color`. An entry for a built-in kind changes only the keys that it gives. An entry for a new kind adds the kind;
`::: risk` then prints a box with the title "Risk". A new kind that gives no `title` has no title line, unless the
document writes one with a `title` attribute. The built-in kinds are `note`, `tip`, `important`, `warning`, and
`caution`, with these bar colors: blue, green, purple, amber, and red.

### Character Styles

A character style is a look that text takes inside a line, and it is named by a class. Write the styles under
`styles.spans`, one entry for each class, and use a class in the text with `[text]` and `{.class}` written directly
after it (see *Writing Markdown* for Markdown, and *Page Templates* for headers, footers, and layers):

```yaml
styles:
  spans:
    label: {bold: true}
    placeholder: {color: "#1F5FBF", italic: true, background: "#EEF3FB"}
    caps: {text-transform: uppercase, letter-spacing: 0.08em, size: 85%}
```

A class is a letter followed by letters, digits, underscores, and hyphens. A character style states only what it
changes, and everything it does not state comes from the text around the span:

| Key | Meaning |
| ---------------- | ------------------------------------------------------------------------------------------- |
| `font` | A bundled family or a family of `fonts` |
| `size` | Points (1 to 400), or a multiple of the size of the text around it: `85%` or `0.85em` (10% to 1000%) |
| `weight` | A weight keyword or a number from 100 to 900 that replaces the weight of the text around it |
| `bold`, `italic` | `true` or `false`; `false` makes the regular face, also inside bold or italic text |
| `color` | `#RRGGBB` or `$name` |
| `background` | A panel color behind the text, as for inline code; `none` clears the panel around the span |
| `text-transform` | `none`, `uppercase`, or `lowercase` |
| `font-variant` | `normal` or `small-caps`; `normal` clears small capitals of the text around the span |
| `small-caps-size` | The size of the small capitals as a share of the span size: `50%` to `100%` or `0.5em` to `1em` |
| `letter-spacing` | A length from -5 to 50 points (a number is points), or `em` of the span size, -0.5 to 5 |

A span that is inside text with a panel (for example inside another span that has a `background`) shows that panel
unless it states its own `background`. A `background` gives the span a panel of its own, and `background: none` clears
the panel of the surrounding text for the text of the span, so a class with `none` that is used inside a span with a
panel leaves a gap in the panel; a class that does not state a `background` keeps the panel around it, and a `color`
alone changes only the color of the text. A later theme layer or a page template that states a `background` color for a
class that said `none` makes it a panel again, and one that states `none` for a class with a `background` clears it.

The limits of `letter-spacing` apply to the value as it is written: a length from -5 to 50 points, or an `em` from -0.5
to 5, and anything outside is an error (`PM0012`). An `em` is then multiplied by the size of the span, and the spacing
that results is held to -5 to 50 points when the text is set, so `5em` on a span of 20 points (100 points) is set at 50
points and `-0.5em` on a span of 40 points (-20 points) at -5 points.

A span changes the face, the size, the color, the panel, the capitals, and the spacing of its text and nothing else: the
height of a line stays that of its paragraph or cell, so a span that is much larger than the text around it needs room.
Where styles meet, the innermost wins: a link inside a span has the color of links, a span inside a link has the color
of the span, and a span with `bold: false` inside bold text is regular. A line may hold any number of spans, and its
width is the sum of the widths of its pieces (with the spacing of each), so a line with spans is broken, justified,
aligned, and cut to fit as one line. A span can be set in small capitals (`font-variant: small-caps`, with an optional
`small-caps-size`; see *Small Capitals*): its size is a share of the size of the span, and a span of
`text-transform: uppercase` with a smaller `size` looks alike but sets every letter at the one smaller size.

The name `spans` is reserved under `styles`, as are the names of the built-in styles, and a page template may have its
own `styles.spans`: its classes are added to those of the theme for the layers of that template, and a class that it
states again changes only the keys that it gives (`none` removes the class). A header or footer cell reads the classes
of the theme (as it does the names of styles), and a layer the classes of its own template. A class that is named in the
text of a theme (a header or footer cell, a text layer, or the title, headings, and empty texts of the signatories) and
defined nowhere is an error (`PM0012`) with the file and the line of the text; one that Markdown names is a warning
(`PM0036`). A wrong value of a key is an error (`PM0012`) with the file and the line, except a `font` that is neither
bundled nor defined, which is `PM0018` like every other font family, and the value stays as the text around it has it.

### Custom Styles

Any other name under `styles` is a custom style with the text keys and the block keys. It is used by name: a header or
footer cell, a text layer, and the group headings of signature blocks use `style: name`. A style that a page template
names must exist, or the template is an error.

```yaml
styles:
  cover-title: {font: Liberation Sans, size: 34, bold: true, color: $accent, line-height: 1.1, space-after: 10}
```

## Footnotes

The `footnotes` section styles the footnotes of *Writing Markdown*: the number in the text, the notes at the bottom of
the page, the rule above them, and the room that they may take. Every key is optional.

```yaml
footnotes:
  numbering: part
  reference: {scale: 0.7, rise: 0.35, color: "#2F6B3A", bold: false, link: true}
  text: {size: 8.5, color: "#374151", indent: 0}
  label: {format: "{n}.", scale: 1, rise: 0, gap: 4}
  rule: {color: "#2F6B3A", width: 0.75, length: 40%, space-before: 8, space-after: 4}
  gap: 3
  max-height: 0.3
```

- `numbering`: `document` (default) numbers the notes through the whole document; `part` starts again at 1 in every
  part.
- `reference`: the number in the text. `scale` (default 0.7) and `rise` (0.35) are multiples of the size of the text
  around it, `color` defaults to the link color, `bold` is off, and `link` (default `true`) makes it a link to the note.
- `text`: the style of the notes. The text keys of a style (`font`, `size`, `color`, `line-height`, `bold`, `italic`,
  `letter-spacing`, `text-transform`, `font-variant`, `small-caps-size`) change only what they state of the body text at
  85 percent of its size, and `indent` is the distance of the notes from the left edge of the content.
- `label`: the number in front of a note. `format` has `{n}` for the number (default `{n}`), `scale` (0.7) and `rise`
  (0.35) are multiples of the size of the note, and `gap` is the space after the label (default 2 pt).
- `rule`: the line between the text and the notes of a page. `color`, `width` (default 0.5 pt; 0 draws no rule),
  `length` (a length, or a percentage of the content width; default 33%), `space-before` (6), and `space-after` (4).
- `gap`: the space between two notes, and between two paragraphs of one note; default 2 pt.
- `max-height`: the most of the content area that the notes of one page may take, as a fraction from 0.1 to 0.9;
  default 0.4.

The text of a note hangs after its label, which links back to the reference. A note that does not fit on a page
continues on the next page, see *Footnotes* in *Writing Markdown*. The part-by-part numbering is a setting of the whole
theme, so it applies to every part of the project that uses the theme.

## Cross-References

The `cross-references` section styles the numbered references of *Writing Markdown* (`@fig:boot`, `[@tbl:a; @tbl:b]`):
the words in front of the number, the separators, the wording of the page form, and the look. Every key is optional;
the example writes short words and a page wording of its own.

```yaml
cross-references:
  prefixes:
    fig: {singular: Fig., plural: Figs.}
    tbl: {singular: Tab., plural: Tabs.}
    sec: {singular: Sec., plural: Secs.}
    eq: {singular: Eq., plural: Eqs.}
    lst: {singular: Listing, plural: Listings}
    app: {singular: Annex, plural: Annexes}
  link: true
  ranges: true
  delimiter: ", "
  range-delimiter: "-"
  page: "{reference}, p. {page}"
  color: "#2F6B3A"
  underline: false
```

- `prefixes`: one map for each kind of target: `fig` (figure), `tbl` (table), `sec` (section), `eq` (equation), `lst`
  (code listing), and `app` (an appendix, a level-1 heading of the appendices; a deeper heading of an appendix is a
  section). `singular` is used for one reference (defaults Figure, Table, Section, Equation, Listing, Appendix) and
  `plural` for a group of several (Figures, Tables, Sections, Equations, Listings, Appendices); a map that gives only
  the singular uses it for both. A reference written `@Fig:boot` capitalizes each word of the prefix.
- `link`: whether the number is a link to its target; default `true`.
- `ranges`: whether three or more consecutive numbers are written as a range, "Figures 1-3"; default `true`.
- `delimiter`: the text between the references of a group and between groups; default `, `. `range-delimiter` is the
  text between the ends of a range; default an en dash.
- `page`: the wording of a reference written `[@fig:boot, page]`; `{reference}` is the reference and `{page}` the label
  of the page; default `{reference} on page {page}`. The template must contain `{reference}`.
- `color` and `underline`: how a reference is drawn; by default as a link (the `link` style).

The numbers themselves are those of the captions and the headings, so the captions keep their own label (`label` of the
`table`, `figure`, and `code` styles). A page template cannot restyle the references; the section belongs to the whole
theme.

## Default Templates

The `defaults` key says which page template a part uses when it names none:

```yaml
defaults:
  parts: {content: body, cover: cover, back-cover: back-cover, toc: toc}
  blank-template: blank
```

The built-in values are `body`, `cover`, `back-cover`, and `toc` (the last is used by the lists as well).
`blank-template` names the template of the blank pages that PrintMark inserts to make a part start on a given side. A
part that names a template which the theme does not define is an error (`PM0023`), and so is a `blank-template` that is
not defined, as soon as a blank page is needed.

## Using a Theme from the Command Line

A theme can be tried without a project:

```bash
printmark guide.md -o guide.pdf --theme themes/report.theme.yaml --page-size a4
```

The `--theme` option is repeatable, and the files apply in the order given, after the themes of a project and below its
`overrides`. The last theme wins key by key: a value that a later theme does not give stays as the earlier theme set it.
A theme file that cannot be read or is not valid is an error and the document is not written; an unknown key in a theme
is a warning that names the file and the line, which `--strict` turns into an error.

A theme on the command line is your choice and not part of the document, so it may be anywhere, also outside the folders
that `--allow-root` allows for the content, and so may the fonts and images that sit beside it, as *Paths and File
Access* explains. Each theme, and each theme that it extends, reads its fonts and images from its own folder only: a
font or an image that a theme names and its folder lacks is reported (`PM0018` or `PM0019`, with the file and the
folder), and a file of the same name in the content is never used in its place. Keep them in or below the folder of the
theme file: an image that a theme draws on every page needs no `resource-path` to be found. The tool never writes the
PDF file or the log over a theme file, or over a file that a theme extends.
