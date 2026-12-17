---
title: Constants
summary: Fixed texts that a theme defines once and fields read as {theme.name}.
tags:
  - authoring
  - design
see-also:
  - metadata/fields
  - metadata
  - theme
  - errors/codes
examples:
  - name: theme
    kind: source
    language: yaml
    save-as: notes.theme.yaml
    description: A theme that defines a company name and a template number, and prints them in the footer.
    content: |
      printmark-theme: 1
      constants:
        template-pn: ON-TPL-100
        company: {name: Orchard Lane Press}
      page-templates:
        default:
          footer:
            all:
              left: "{theme.company.name} / {theme.template-pn}"
              right: "Page {page}"
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that applies the theme; it has no metadata for the constants.
    content: |
      printmark: 1
      strict: true
      theme: [notes.theme.yaml]
      metadata: {title: Orchard Plan}
      files: [a.markdown]
  - name: text
    kind: source
    language: markdown
    save-as: a.markdown
    description: The text of the document.
    content: |
      # Orchard Plan

      Plant the rows in spring.
---
Constants are texts that belong to the style of a document, such as a company name, a form number, or a legal line.
A theme defines them under `constants`, and fields read them as `{theme.name}`, so every project that uses the theme
prints the same text and a metadata key can never change it. The theme [[#theme]] defines two constants,
[[#project]] applies it, and [[#text]] is the document.

## Syntax

- Nested maps flatten to dotted names: `company: {name: X}` is `{theme.company.name}`. Items of a list are named
  `0`, `1`, and so on.
- A name uses letters, digits, `-`, and `_`, and starts with a letter or a digit. Another name is a `PM0012` error,
  and the entry is dropped.
- A value is literal text and is never expanded again, so a constant cannot contain a field.
- The value `none` is an empty constant, and `constants: none` clears the constants of the lower layers.

## Layers

A constant can be changed by a theme that is applied later, by `overrides` of the project, and by the theme files that a
host adds, but never by metadata. When the metadata also has the path `theme.name`, the constant wins and the compiler
reports a `PM0016` warning.

## Diagnostics

An undefined constant is `PM0015` (information, a warning in strict mode): define it under `constants`, or write
`{theme.name|default}`. A constant name that is not valid is `PM0012`. See [[metadata/fields]] for fields.
