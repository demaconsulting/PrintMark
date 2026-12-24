---
title: Cross-reference style
summary: Words and look of references.
aliases:
  - reference-style
  - crossref-style
tags:
  - design
  - theme
see-also:
  - markdown/references
  - theme/inline
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: refs.theme.yaml
    description: Short words for the prefixes, a page template of its own, and references in the accent color without underline.
    content: |
      printmark-theme: 1
      palette: {accent: "#2F6B3A"}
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
        color: $accent
        underline: false
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [refs.theme.yaml]
      metadata: {title: Orchard Atlas}
      files: [atlas.markdown]
  - name: atlas
    kind: source
    language: markdown
    save-as: atlas.markdown
    description: A document with references.
    content: |
      # Orchard Atlas

      See @fig:plan and [@fig:plan, page].

      ![The orchard plan](plan.svg){#fig:plan}
  - name: plan
    kind: source
    language: xml
    save-as: plan.svg
    description: The picture of the figure.
    content: |
      <svg xmlns="http://www.w3.org/2000/svg" width="120" height="60"><rect width="120" height="60" fill="#8CC084"/></svg>
---
The `cross-references` section of a theme styles the references of [[markdown/references]].
The theme [[#theme]] is applied by [[#project]] to [[#atlas]] (with the picture
[[#plan]]). Every key is optional; a key left out keeps the built-in value.

## The words

`prefixes` has one map for each kind of target: `fig` (figure), `tbl` (table), `sec` (section), `eq` (equation), `lst`
(listing), and `app` (an appendix, a level-1 heading of the appendices). Each has the `singular` word (default
Figure, Table, Section, Equation, Listing, Appendix) and the `plural` word, used for a group of several (Figures,
Tables, Sections, Equations, Listings, Appendices). A map that gives only the singular uses it for both. A reference
written `@Fig:a` capitalizes each word.

## Separators and ranges

`delimiter` stands between the references of a group (default `, `). With `ranges` (default `true`), three or more
consecutive whole numbers are written as a range with `range-delimiter` between its ends (default an en dash).

## Pages

`page` is the template of a reference written `[@fig:a, page]`: `{reference}` stands for the reference and `{page}`
for the label of the page (default `{reference} on page {page}`).

## The look

`link` (default `true`) makes every number a link to its target. The references take the style of links, unless
`color` or `underline` say otherwise.
