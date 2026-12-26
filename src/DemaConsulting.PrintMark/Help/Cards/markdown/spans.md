---
title: Spans
summary: Inline classes such as [text]{.term}, the theme styles they use, and small caps.
tags:
  - authoring
  - design
  - markdown
see-also:
  - markdown
  - metadata/fields
  - theme/typography
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: spans.theme.yaml
    description: A theme that defines the span classes term and placeholder.
    content: |
      printmark-theme: 1
      styles:
        spans:
          term: {font-variant: small-caps, small-caps-size: 85%}
          placeholder: {color: "#1F5FBF", italic: true}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [spans.theme.yaml]
      files: [spans.markdown]
  - name: text
    kind: source
    language: markdown
    save-as: spans.markdown
    description: A document that uses both classes.
    content: |
      # Notes on spans

      The [PrintMark]{.term} compiler keeps a [placeholder]{.placeholder} until you replace it.
---
A span styles a piece of text inside a paragraph, a heading, a table cell, or a header: `[text]{.class}`. The `{` must
follow the `]` directly, and the marker is `{.name}`, where the name is a letter followed by letters, digits,
`_`, and `-`. Empty brackets, an escaped character, and a `{` that is separated from the `]` are not spans.
The class must be defined in the `styles.spans` map of a theme: the theme [[#theme]] defines two,
[[#project]] applies it, and [[#text]] uses them.

The attribute list may hold more, as in Pandoc: `[text]{.term #id key=value}`. Only the first class is used. The
identifier, the pairs (including `style="..."`), and further classes are ignored and reported as `PM0051` (information,
once for each name); the text stays. A list with no class (`[text]{style="color:red"}`) is not a span and prints the
text alone. Braces with no class, identifier, or pair (`[text]{field}`) are text. See [[markdown/pandoc]].

## Keys of a span class

`font`, `size`, `weight`, `bold`, `italic`, `color`, `background`, `text-transform` (`none`, `uppercase`, `lowercase`),
`letter-spacing`, `font-variant` (`normal` or `small-caps`), and `small-caps-size`. A class set to `none` is removed.

## Small caps

Small caps is a theme feature: set `font-variant: small-caps` on a text style or on a span class, and write the text
as a span in Markdown. `small-caps-size` is 50 to 100 percent (0.5em to 1em), 80 percent by default.

## Break hints

`<wbr>` and the zero-width space (U+200B) are invisible places where a long word may break; `&shy;` (U+00AD) is an
optional hyphen, drawn, in the font of the text, only where the line breaks there. They work in paragraphs, headings,
table cells, and `<code>...</code>` (and typed U+200B or U+00AD in a backtick span); hints are tried before the
automatic points, and copied text has the word whole. `<wbr>` is not reported. Inside a backtick span `<wbr>` and
`&shy;` stay as typed (CommonMark), so write the element `<code>a<wbr>b</code>` to break there. See
[[markdown/tables]].

## Typography facts

Kerning is on by default. The text is left aligned unless the theme sets `justify: true`. Widows and orphans are 1 to 10
lines, 2 by default. There is no hyphenation: lines break at spaces and after hyphens. Heading anchors ignore spans, so
`# Notes [on]{.term} spans` has the anchor `notes-on-spans`.

## Diagnostics

- `PM0036` (warning, once per class): the class is not defined under `styles.spans`, and the text is drawn without it.
- `PM0035` (warning, error in strict; once for each distinct code point): no font of the fallback chain has a character,
  so it is replaced by `?`. Symbols such as check marks, arrows, and emoji are drawn from the fallback fonts and are not
  reported.
