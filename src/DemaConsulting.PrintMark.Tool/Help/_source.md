---
name: printmark-tool
schema: 2
title: PrintMark
summary: Built-in help of printmark, the tool that compiles Markdown files into a tagged PDF file.
---
{{tool}} compiles one or more Markdown files into one print-ready PDF file, in pure .NET, without Pandoc or a
browser. The PDF file is tagged for accessibility and embeds its fonts. The same input files, options, and .NET
runtime, with the same `SOURCE_DATE_EPOCH` (or none), give an identical file. A project file and YAML themes add
covers, contents pages, headers and footers, tables, figures, diagrams, and signature blocks.

Name the Markdown files and the PDF file to write, as in `{{tool}} guide.md --output guide.pdf`, or name a project
file, as in `{{tool}} --project printmark.yaml`. Every other operation is an option. The only command is
`{{tool}} help`, which must be the first argument and takes topic names, such as `{{tool}} help command-line`.

The topics about the files that you write (the project, the metadata, the Markdown, the diagnostics, and more) come
from the PrintMark library, and the tool adds the command line to the ones that it controls. The topics
`getting-started`, `command-line`, and `self-validation` are about the tool alone.
