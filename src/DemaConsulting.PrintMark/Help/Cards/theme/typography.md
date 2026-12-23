---
title: Typography and styles
summary: Text and block styles, spans, letter spacing, and fonts.
tags:
  - design
  - theme
see-also:
  - theme
  - theme/headings
  - theme/blocks
  - theme/inline
  - theme/tables
  - markdown/spans
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: type.theme.yaml
    description: Styles for the body, headings, code, and quotes, a span class, and a custom style in the header.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      typography: {kerning: true, justify: true, widows: 3, orphans: 3, script-scale: 0.7, superscript-rise: 0.35, subscript-drop: 0.15, break-tokens: false}
      styles:
        body: {size: 10.5, line-height: 1.5, space-after: 6}
        h1: {size: 24, color: $accent, text-transform: uppercase, letter-spacing: 0.04em}
        h2: {font-variant: small-caps, small-caps-size: 85%}
        callout: {italic: true, color: $accent, size: 9}
        code: {size: 9, padding: 8}
        quote: {indent: 24}
        spans:
          label: {bold: true, color: $accent}
      page-templates:
        default:
          header:
            all:
              center: {text: Internal, style: callout}
  - name: fonts
    kind: snippet
    language: yaml
    save-as: fonts.theme.yaml
    description: A font family with four faces and a body style that uses it; the font files are not part of the card.
    content: |
      printmark-theme: 1
      fonts:
        Brand:
          regular: fonts/Brand-Regular.ttf
          bold: fonts/Brand-Bold.ttf
          italic: fonts/Brand-Italic.ttf
          bold-italic: fonts/Brand-BoldItalic.ttf
      styles:
        body: {font: Brand}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [type.theme.yaml]
      metadata: {title: Style Sheet}
      files: [sheet.markdown]
  - name: sheet
    kind: source
    language: markdown
    save-as: sheet.markdown
    description: A document that uses the span class; the custom style is used by the header.
    content: |
      # Style Sheet

      ## Notes

      A [new]{.label} paragraph in the body style.
---
The look of every kind of text is a style under `styles`. The theme [[#theme]] changes some of them;
[[#project]] applies it to [[#sheet]].

## Typography

`typography` sets the text flow for the whole document: `kerning` (`true` by default), `justify` (`false`: ragged
right), and `widows` and `orphans` (1 to 10, default 2), the fewest lines of a paragraph that may move to the top or
stay at the bottom of a page. There is no hyphenation.

`script-scale` (0.3 to 1, default 0.7), `superscript-rise` (0 to 1, default 0.35), and `subscript-drop` (0 to 1,
default 0.15) set the size and shift of superscripts and subscripts, see [[markdown/lists]].

`break-tokens` (`false`) lets long words of text break after `_ . / \ - :` and at camelCase boundaries; tables
and inline code have their own switch, on by default.

## Keys

- Text keys, for `body`, `h1` to `h6`, `toc-title`, `toc-1` to `toc-6`, and a custom style (`code`, `table`, and
  `caption` take them too, among keys of their own): `font`, `size` (1 to 400), `color`, `line-height` (0.5 to 5),
  `bold`, `italic`.
- Block keys, for the same styles except `code`, `table`, and `caption`, add `space-before` and `space-after`
  (0 to 1000), `align` (`left`, `center`, `right`, `justify`), `keep-with-next`, `keep-space-at-top`, `start`
  (`any`, `next`, `recto`, `verso`), `letter-spacing`, `text-transform` (`none`, `uppercase`, `lowercase`),
  `font-variant` (`normal`, `small-caps`), and `small-caps-size`. The styles `toc-1` to `toc-6` add `indent`.
- `code`, `quote`, `list`, `rule`, `link`, `inline-code`, `figure`, `table`, and `caption` have key sets of their own
  and do not take these two sets as they are: a key that a style lacks is an unknown key (`PM0013`), so follow the
  card of the style (the links below the table name it).
- `letter-spacing` is a number of points or a length such as `0.08em`, from -5 to 50 points; a percentage is an
  error. `small-caps-size` is 50% to 100% (or 0.5em to 1em), default 80%.
- A color is `#RRGGBB` or `$name` from the palette, see [[theme]].

## Names of styles

| Name | What it styles |
| --- | --- |
| `body`, `h1` to `h6` | Paragraphs, and the headings. Built in: Liberation Sans 11 points, headings 26 to 11. |
| `furn` | Headers, footers, and layer text: 9 points, `#4B5563`. |
| `toc-title`, `toc-1` to `toc-6` | The title and the entries of a contents page. |
| `table`, `code`, `quote`, `list` | The blocks; `code`, `quote`, and `list` have keys of their own. |
| `definitions` | Definition lists. |
| `rule`, `link`, `caption`, `figure` | Rules, links, the table caption, and figures. |
| `admonitions`, `inline-code` | Boxes per kind, and the text in backticks. |
| `spans` | Classes for `[text]{.class}`: `font`, `size`, `bold`, `italic`, `color`, `background`, and more. |
| any other name | A custom block style, based on `furn`, that a cell or a layer names in its `style`. |

The contents styles are described in [[theme/toc]], and the table style in [[theme/tables]]. Headings are
in [[theme/headings]]; quotes, lists, admonitions, and rules in [[theme/blocks]]; spans, inline code,
and links in [[theme/inline]]; code in [[theme/code]]; figures and captions in [[theme/figures]].

## Fonts

A `font` can name a built-in family (from the Fonts packages): Liberation Sans, Liberation Serif,
Liberation Mono, Noto Sans, Noto Sans Math, Noto Sans Symbols, Noto Sans Symbols 2, or Noto Emoji.
`fonts` maps a family name to the files of its `regular`, `bold`, `italic`, and `bold-italic` faces, as in
[[#fonts]]; `regular` is required, and paths are
relative to the theme file, then to `resource-path`. A family that the theme defines wins over a built-in
family of the same name. A `font` that is neither built in nor defined is `PM0018`, and the previous font stays.
The font files must exist when the project is compiled, so [[#fonts]] is checked as a theme but not compiled.

Every character that the font of the text lacks is drawn with the first face of a fixed chain that has it: Liberation
(Sans, Serif, or Mono, as the font asks), Noto Sans, Noto Sans Math, Noto Sans Symbols, Noto Sans Symbols 2, and
Noto Emoji (monochrome), so check marks, arrows, mathematical symbols, and emoji render even when a theme font lacks
them. Each face is embedded once as a subset; installed fonts are never used.

## Diagnostics

- `PM0012`: a style that is not a map (a key such as `x-note` under `styles` is a style name), or a bad value.
- `PM0036` (warning): a Markdown span class that `styles.spans` does not define; see [[markdown/spans]].
- `PM0035` (warning, error in strict): no font has a character (such as a private-use code point); it becomes `?`,
  reported once for each distinct code point.
- `PM0018`: an unknown font family or a font file that cannot be used.
