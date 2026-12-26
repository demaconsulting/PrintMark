---
title: Quotes, lists, admonitions, and rules
summary: Quotes, lists, admonitions, and rules.
aliases:
  - quotes
  - blockquote
  - lists
  - admonitions
  - rules
  - definitions
  - tasks
tags:
  - design
  - theme
see-also:
  - markdown
  - markdown/lists
  - theme/typography
  - theme/inline
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: blocks.theme.yaml
    description: A quote with a bar, a list with its own bullets, task boxes and spacing, a definition list, a rule, and two admonition kinds.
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
          task-unchecked: "☐"
          task-checked: "☑"
          task-color: $accent
        definitions:
          term: {font: Liberation Sans, size: 11, color: $accent, line-height: 1.3, weight: bold, bold: true, italic: false, letter-spacing: 0.02em, text-transform: none, font-variant: normal, small-caps-size: 85%}
          indent: 28
          term-gap: 2
          item-spacing: 8
          space-before: 4
          space-after: 8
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
    description: A document with a quote, a tight list, a loose list, a task list, a definition list, two admonitions, and a rule.
    content: |
      # Orchard Rules

      > Water first, then wait.

      - Prune in winter
        - Cut dead wood
      - Mulch in spring

      - Pick ripe fruit

      - Store it cool

      Before the frost:

      - [x] Count the crates
      - [ ] Label the shelves

      Windfall
      : Fruit that fell before it was picked.
      ::: note
      Check the stakes after a storm.
      :::

      ::: harvest
      Apples keep best in a cellar.
      :::

      ---

      The end.
---
Block quotations, lists, definition lists, admonition boxes, and thematic breaks (`---` in Markdown) each have a
style under `styles`. The theme [[#theme]] restyles all of them; [[#project]] applies it to
[[#rules]]. How to write them is in [[markdown]] and [[markdown/lists]].

## Quote

`quote` has `color` (the text), `bar-color` and `bar-width` (the bar at the left, 0 to 50 points), `indent` (0 to
200), `space-before`, and `space-after` (0 to 1000). The text keys such as `size` belong to `body`, see
[[theme/typography]].

## List

`list` has `indent` (per level, 0 to 200), `bullets`, `item-spacing` (between the items of a tight list),
`loose-item-spacing` (between the items of a list with blank lines, 0 to 200), `space-before`, `space-after`, and
`line-height` (0.5 to 5). `bullets` is a list of characters, one for each nesting level, and the last one repeats.

The items of a task list (`- [ ]` and `- [x]`) show a box instead of the bullet or number: `task-unchecked`
(default `☐`) for an open task, `task-checked` (default `☑`) for a done one, and `task-color` for the color of the
boxes (the text color by default). The boxes are drawn with the fallback fonts, so any symbol works.

## Definitions

`definitions` styles a definition list: a term, with its definitions indented below it. `term` is a map of text
keys (`font`, `size`, `color`, `line-height`, `weight`, `bold`, `italic`, `letter-spacing`, `text-transform`,
`font-variant`, and `small-caps-size`, see [[theme/typography]]); the terms are the body text in bold, and a
key that you leave out keeps that. `indent` (0 to 200, default 24) is how far the definitions are indented,
`term-gap`
(0 to 200, default 2) is the space between a term and its definition and between two definitions of one term,
`item-spacing` (0 to 200, default 8) is the space between one term with its definitions and the next, and
`space-before` and `space-after` (0 to 1000, default 0 and 8) are the space above and below an outermost list.

## Admonitions

`admonitions` maps a kind to its box: `fill` (the background), `border`, `bar` (the thick bar at the left), `title`
(the text above the box text), and `title-color`. A key that you leave out keeps its value. The kinds are `note`,
`tip`, `important`, `warning`, and `caution`; any other name is a new kind, drawn like a note until you set its keys.

## Rule

`rule` has `color`, `thickness` (0.1 to 50 points), `space-before`, and `space-after`.

## Diagnostics

`PM0012`: a color that is not `#RRGGBB` or `$name`, a number outside its range, or a style that is not a map.
