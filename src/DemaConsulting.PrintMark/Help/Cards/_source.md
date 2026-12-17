---
name: printmark-library
schema: 2
title: PrintMark
summary: Write projects, Markdown, and themes for PrintMark, and read its diagnostics.
children:
  - project
  - metadata
  - markdown
  - navigation
  - theme
  - signatures
  - revisions
  - attachments
  - pdfa
  - errors
  - limits
  - files
---
PrintMark compiles Markdown into a print-ready, tagged PDF file in pure .NET. These cards say how to write what it
reads and how to read what it reports; they hold no command-line text, so any host can serve them.

A document is a list of Markdown files, or a project file (`printmark.yaml`, or an imported Pandoc defaults file)
that adds parts, metadata, themes, and output settings. A theme is a YAML file that styles the pages. Problems are
never exceptions: Markdown that cannot be rendered is written as readable text and reported as a diagnostic with a
stable `PM` code.

Start with the project, the metadata, or the Markdown, use the theme card for the look of the pages, and use the errors
card when the compiler reports something.
