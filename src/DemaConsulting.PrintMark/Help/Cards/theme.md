---
title: Themes
summary: How a YAML theme styles the pages.
tags:
  - design
  - theme
children:
  - page-templates
  - header-footer
  - layers
  - typography
  - tables
  - toc
see-also:
  - project/schema
  - metadata/fields
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: orchard.theme.yaml
    description: A theme with a palette, a constant, typography, a heading style, and a footer.
    content: |
      printmark-theme: 1
      extends: default
      palette: {accent: "#2F6B3A"}
      constants: {company: Orchard Lane Press}
      typography: {justify: true, widows: 3}
      styles:
        h1: {color: $accent, size: 24}
      page-templates:
        default:
          size: a4
          footer:
            all:
              left: "{theme.company}"
              right: "Page {page}"
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme.
    content: |
      printmark: 1
      strict: true
      theme: [orchard.theme.yaml]
      metadata: {title: Orchard Plan}
      files: [plan.markdown]
  - name: plan
    kind: source
    language: markdown
    save-as: plan.markdown
    description: The text of the document.
    content: |
      # Orchard Plan

      Plant the rows in spring.
---
A theme is a YAML file that styles the pages; the project names its files in `theme`, see [[project/schema]]. The
example [[#theme]] is applied by [[#project]] to [[#plan]].

## Keys

The file starts with `printmark-theme: 1` (else `PM0012`). The other root keys are `extends`, `name` (unused),
`palette`, `fonts`, `constants`, `typography`, `heading-numbers`, `navigation`, `signatories`, `revisions`, `styles`,
`defaults`, and `page-templates`. An unknown key is `PM0013`; `x-` keys are free at the root only.

## Layers

`extends` is `default` or a path relative to the theme file; a cycle or a chain deeper than {{maxExtendsDepth}} is
`PM0020`. Maps merge by key, and a scalar, a list, or `none` replaces the lower value; the `layers` of a page
template merge by `id`. The order of the layers is in [[project/schema]]; a host can give a theme as text.

## Values

- `palette`: `#RRGGBB` colors, used as `$name`. Built in: `ink`, `muted`, `running`, `link`, `panel`, `hairline`,
  `bar`.
- `constants`: texts read as `{theme.name}`, see [[metadata/constants]].
- `typography`: `kerning` (`true`), `justify` (`false`), `widows`, `orphans` (1 to 10, default 2); no hyphenation.
- `heading-numbers`: `enabled` (`false`), `format` (`{1}.{2}...`), `depth` 1 to 6, `gap`.
- `defaults`: `parts` (`content`, `cover`, `back-cover`, `toc`) names the page template of each kind of part, and
  `blank-template` the one of an inserted blank page.
- Lengths: `pt` (default), `mm`, `cm`, `in`, `em`, `%`. Fonts: the bundled Liberation families, or `fonts`.

## Diagnostics

A wrong value is a `PM0012` error that names the key and the range. A page layer that cannot draw is `PM0019` or
`PM0022`, a symbol replaced by a look-alike `PM0035`, and an undefined span class `PM0036`.
