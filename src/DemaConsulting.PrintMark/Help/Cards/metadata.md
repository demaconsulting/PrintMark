---
title: Metadata
summary: Where metadata comes from and how the PDF information and date are set.
tags:
  - authoring
  - project
children:
  - fields
  - constants
see-also:
  - project/schema
  - markdown
  - errors
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project whose metadata sets the title, authors, subject, keywords, and a version.
    content: |
      printmark: 1
      language: en-US
      metadata:
        title: Field Report
        author: [{name: Ada Quill}, {name: Sam Reed}]
        subject: Soil survey
        keywords: [soil, survey]
        version: "1.2"
      files: [intro.markdown]
  - name: intro
    kind: source
    language: markdown
    save-as: intro.markdown
    description: A Markdown file with front matter; the project metadata wins over it for the same key.
    content: |
      ---
      title: Overridden by the project
      reviewer: B. Editor
      ---
      # Introduction

      Readings were taken daily.
---
Metadata describes the document: its title, authors, subject, keywords, language, and any key that your headers,
footers, output template, signatories, and revision history read as fields (see [[metadata/fields]]). The example
[[#project]] sets the common keys, and [[#intro]] adds front matter.

## Where it comes from

From the lowest priority to the highest:

1. the YAML front matter of the input files, in file order;
2. the files of `metadata-files`, in order;
3. the project `language`, then the project `metadata`;
4. what the host sets: dotted paths such as `author.0.name` ([[project/api]]), then the title, then the author.

Maps merge by key, and scalars and lists replace. A broken front matter block is a `PM0012` warning, and the file is
still printed.

## The title and the PDF information

The title is the metadata `title`, else the first level-1 heading, else the first file name, else `Untitled`. The PDF
information takes the author from `author` (text, a list of text, or a list of maps with `name`), the subject from
`subject` else `description`, the keywords from `keywords` (a list or comma-separated text), and the language from
`language` else `lang` (default `en-US`). A language must look like `en-US`, or the compiler reports `PM0012`.
The producer is always `DemaConsulting.PrintMark`, and the PDF always carries the PDF/UA marker.

## Dates

The compiler never reads the clock, so the same input gives the same file. A creation date is written only when the
host sets one, or when PDF/A or attachments are on; then the date is the host's date, else the metadata `date` (read as
UTC), else 1970-01-01 with the information `PM0033`. The metadata `date` alone does not set a date.

## Diagnostics

`PM0012`: a bad language, metadata key, or file. `PM0033`: the fixed date. `PM0015`, `PM0016`: fields. `PM0037`: a list
index.
