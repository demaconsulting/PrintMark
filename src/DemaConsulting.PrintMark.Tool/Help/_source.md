---
name: printmark
schema: 2
title: PrintMark
summary: Built-in help of printmark, the tool that compiles Markdown files into a tagged PDF file.
---
{{tool}} compiles one or more Markdown files into one print-ready PDF file, in pure .NET, without Pandoc or a
browser. The PDF file is tagged for accessibility, embeds its fonts, and is identical for identical input.

Name the Markdown files and the PDF file to write, as in `{{tool}} guide.md --output guide.pdf`. Every other
operation is an option. The only command is `{{tool}} help`, which must be the first argument and takes topic
names, such as `{{tool}} help command-line`.
