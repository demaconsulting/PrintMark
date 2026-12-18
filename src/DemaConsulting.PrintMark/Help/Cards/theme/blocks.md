---
title: Quotes, lists, admonitions, and rules
summary: Quotes, lists, admonitions, and rules.
aliases:
  - quotes
  - blockquote
  - lists
  - admonitions
  - rules
tags:
  - design
  - theme
see-also:
  - markdown
  - theme/typography
  - theme/inline
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: blocks.theme.yaml
    description: A quote with a bar, a list with its own bullets and spacing, a rule, and two admonition kinds.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
      styles:
        quote: {color: "#374151", bar-color: $accent, bar-width: 3, indent: 20, space-before: 8, space-after: 8}
        list:
          indent: 22
          bullets: ["•", "-"]
          item-spacing: 2
          loose-item-spacing: 8
          space-before: 4
          space-after: 8
          line-height: 1.4
        rule: {color: $accent, thickness: 1.5, space-before: 12, space-after: 12}
        admonitions:
          note: {fill: "#F0FDF4", border: "#BBF7D0", bar: $accent, title: Remember, title-color: "#14532D"}
          harvest: {fill: "#FFFBEB", border: "#FDE68A", bar: "#D97706", title: Harvest, title-color: "#92400E"}
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [blocks.theme.yaml]
      metadata: {title: Orchard Rules}
      files: [rules.markdown]
  - name: rules
    kind: source
    language: markdown
    save-as: rules.markdown
    description: A document with a quote, a tight list, a loose list, two admonitions, and a rule.
    content: |
      # Orchard Rules

      > Water first, then wait.

      - Prune in winter
        - Cut dead wood
      - Mulch in spring

      - Pick ripe fruit

      - Store it cool

      ::: note
      Check the stakes after a storm.
      :::

      ::: harvest
      Apples keep best in a cellar.
      :::

      ---

      The end.
---
Block quotations, lists, admonition boxes, and thematic breaks (`---` in Markdown) each have a style under `styles`.
The theme [[#theme]] restyles all four; [[#project]] applies it to
[[#rules]]. How to write them is in [[markdown]].

## Quote

`quote` has `color` (the text), `bar-color` and `bar-width` (the bar at the left, 0 to 50 points), `indent` (0 to
200), `space-before`, and `space-after` (0 to 1000). The text keys such as `size` belong to `body`, see
[[theme/typography]].

## List

`list` has `indent` (per level, 0 to 200), `bullets`, `item-spacing` (between the items of a tight list),
`loose-item-spacing` (between the items of a list with blank lines, 0 to 200), `space-before`, `space-after`, and
`line-height` (0.5 to 5). `bullets` is a list of characters, one for each nesting level, and the last one repeats.

## Admonitions

`admonitions` maps a kind to its box: `fill` (the background), `border`, `bar` (the thick bar at the left), `title`
(the text above the box text), and `title-color`. A key that you leave out keeps its value. The kinds are `note`,
`tip`, `important`, `warning`, and `caution`; any other name is a new kind, drawn like a note until you set its keys.

## Rule

`rule` has `color`, `thickness` (0.1 to 50 points), `space-before`, and `space-after`.

## Diagnostics

`PM0012`: a color that is not `#RRGGBB` or `$name`, a number outside its range, or a style that is not a map.
