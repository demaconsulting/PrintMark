---
title: Character styles, inline code, and links
summary: Spans, inline code, and links.
aliases:
  - spans
  - inline-code
  - links
tags:
  - design
  - theme
see-also:
  - markdown/spans
  - markdown/links
  - theme/typography
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: inline.theme.yaml
    description: Three span classes, inline code with a panel, and links without an underline.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      styles:
        spans:
          label: {font: Liberation Serif, size: 10, weight: bold, bold: true, italic: true, color: $accent, background: "#FEF3C7"}
          shout: {text-transform: uppercase, letter-spacing: 0.05em}
          tiny: {font-variant: small-caps, small-caps-size: 85%}
        inline-code: {font: Liberation Mono, size: 9.5, color: "#7C2D12", background: "#F3F4F6", break-tokens: true}
        link: {color: $accent, underline: false}
  - name: scaled
    kind: snippet
    language: yaml
    save-as: scaled.theme.yaml
    description: Inline code that follows the text size; it has a scale instead of a size, and no panel.
    content: |
      printmark-theme: 1
      styles:
        inline-code: {scale: 0.9, background: none}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [inline.theme.yaml]
      metadata: {title: Orchard Words}
      files: [words.markdown]
  - name: words
    kind: source
    language: markdown
    save-as: words.markdown
    description: A document that uses the three classes, inline code, and a link.
    content: |
      # Orchard Words

      A [new]{.label} tree, [stop]{.shout} and [read]{.tiny} the tag, then run `prune` and visit
      [the orchard](https://example.com/orchard).
---
A span class styles part of a line, `inline-code` styles the text in backticks, and `link` styles links. The theme
[[#theme]] defines all three; [[#project]] applies it to [[#words]]. How to write spans is in
[[markdown/spans]].

## Spans

`styles.spans` maps a class name to a style. The name is a letter followed by letters, digits, underscores, and
hyphens; use it as `[text]{.name}`. An undefined class is `PM0036` in a document. The keys are `font`, `size` (1 to
400 points, or `85%` and `0.85em` of the surrounding size), `weight`, `bold`, `italic`, `color`, `background` (`none`
clears
the panel of the text around), `text-transform` (`none`, `uppercase`, `lowercase`), `letter-spacing` (points or
`em`, no percentage), `font-variant` (`normal`, `small-caps`), and `small-caps-size` (50% to 100%). A class that a
lower theme defines keeps the keys that you leave out; `none` as the value removes the class.

## Inline code

`inline-code` has `font`, `size`, `scale`, `color`, `background`, and `break-tokens`:

- `font`: the family; the default is the family of the `code` style, Liberation Mono.
- `size`: an absolute size, 1 to 400 points, that does not follow the surrounding text. Unset unless you give it.
- `scale`: a multiple of the surrounding size, 0.3 to 3, default `0.9`.
- `color`: the default is the color of the surrounding text.
- `background`: a color for a panel behind the text, or `none`. The default is no panel of its own.
- `break-tokens`: `true` by default. An identifier or path that is wider than a line breaks at your hints first
  (`<wbr>`, U+200B, `&shy;`; they work either way), then after `_ . / \ - :` and at camelCase boundaries (not between a
  hyphen and a digit), then, for a span of 20 characters or fewer, at all its natural points, then anywhere; only a
  hint's hyphen is drawn, and extracted text keeps the original. `false` skips the natural points: it breaks only
  between characters, or after the hyphens of a word of more than 20 characters (the standard Unicode UAX #14 wrap).
  A code span of 20 characters or fewer stays whole at every separator while it fits a line. Inside
  backticks `<wbr>` and `&shy;` stay as typed; use `<code>a<wbr>b</code>` or type U+200B or U+00AD.

Give `size` or `scale`, not both: both in one map is a `PM0012` error at the `scale`, and neither value is
applied (the previous value stays). A value out of its range is also `PM0012` and is not applied. The snippet
[[#scaled]] uses `scale`.

## Links

`link` has `color` and `underline` (`true` or `false`). The links inside the document and to the web use it.

## Diagnostics

`PM0012`: a `size` and a `scale` together, a class name that is not valid, or a length outside its range.
