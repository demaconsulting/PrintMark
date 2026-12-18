---
title: Code blocks style
summary: Code block fonts, colors, and line numbers.
aliases:
  - code-highlighting
  - syntax-colors
tags:
  - design
  - theme
see-also:
  - markdown/code
  - theme/inline
  - theme/typography
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: code.theme.yaml
    description: A light code block with numbered lines, a highlight color, and a color for each kind of token.
    content: |
      printmark-theme: 1
      styles:
        code:
          font: Liberation Mono
          size: 9
          color: "#1F2328"
          line-height: 1.35
          bold: false
          italic: false
          background: "#F6F8FA"
          padding: 8
          space-before: 8
          space-after: 10
          highlight: "#FFF8C5"
          line-number-color: "#8C959F"
          number: true
          label: "Listing {n} - "
          tokens:
            keyword: "#CF222E"
            type: "#0550AE"
            string: "#0A3069"
            comment: "#6E7781"
            number: "#0550AE"
            preprocessor: "#8250DF"
            property: "#953800"
            tag: "#116329"
            variable: "#953800"
            punctuation: "#24292F"
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [code.theme.yaml]
      metadata: {title: Code Sample}
      files: [sample.markdown]
  - name: sample
    kind: source
    language: markdown
    save-as: sample.markdown
    description: A document with a captioned listing that has a highlighted line, and a YAML block.
    content: |
      # Code Sample

      ```csharp {caption="Count trees" highlight="2"}
      var trees = 12; // a count
      var name = "apple";
      return trees;
      ```

      ```yaml
      row: {tree: apple, count: 3}
      ```
---
The `code` style under `styles` controls every code block; how to write a fence is in
[[markdown/code]]. The theme [[#theme]] restyles the blocks of
[[#sample]], which [[#project]] compiles.

## Keys

- Text keys, as in [[theme/typography]]: `font`, `size`, `color`, `line-height`, `bold`, `italic`.
  The built-in font is Liberation Mono.
- `background`: the panel behind the block, a color or `none`; `padding`: 0 to 100 points inside the panel.
- `space-before` and `space-after`: 0 to 1000 points.
- `highlight`: the color behind the lines of a fence option `highlight`.
- `number`: `true` numbers the lines of every block, and `line-number-color` colors the numbers.
- `label`: the caption label of a block with a `caption`, default `Listing {n}: `.
- `tokens`: the colors of the highlighted text, one key for each kind of token.

## Token colors

`tokens` has one color for each of these kinds: `keyword`, `type`, `string`, `comment`, `number`, `preprocessor`,
`property`, `tag`, `variable`, and `punctuation`. A kind that you leave out keeps its color. A language that is not
highlighted is shown in the `color` of the block.

## Diagnostics

`PM0012`: a color that is not `#RRGGBB` or `$name`, a `padding` above 100, or a `tokens` value that is not a map.
