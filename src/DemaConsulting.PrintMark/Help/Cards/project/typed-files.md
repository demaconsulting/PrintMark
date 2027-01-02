---
title: Typed files
summary: Code, text, and picture files in a part.
tags:
  - authoring
  - project
see-also:
  - project/parts
  - markdown/code
  - markdown/figures
  - errors/codes
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project whose parts mix a Markdown file, a code file with a caption and a label, a log, and a diagram.
    content: |
      printmark: 1
      strict: true
      metadata: {title: Blinker Report}
      files:
        - report.markdown
        - {path: rtl/blink.vhd, caption: "The blinker", label: "lst:blink", line-numbers: true, highlight: "2"}
        - {path: build.log, caption: "Build output", lines: "1-2"}
        - {path: flow.mmd, caption: "The flow", label: "fig:flow", width: 60%}
  - name: report
    kind: source
    language: markdown
    save-as: report.markdown
    description: The Markdown file; it refers to the listing and the figure, and includes lines of a file in a fence.
    content: |
      # Report

      The code is in @lst:blink and the flow in @fig:flow.

      ```vhdl {include="rtl/blink.vhd" lines="1" caption="The entity"}
      ```
  - name: blink
    kind: source
    language: text
    save-as: rtl/blink.vhd
    description: The VHDL file that the project lists as code.
    content: |
      entity blink is port (clk : in std_logic; led : out std_logic); end blink;
      architecture rtl of blink is begin led <= clk; end rtl;
  - name: log
    kind: source
    language: text
    save-as: build.log
    description: The log, shown as preformatted text; a line that looks like a heading is not one.
    content: |
      Build started
      # not a heading
      Build finished
  - name: flow
    kind: source
    language: text
    save-as: flow.mmd
    description: The Mermaid diagram, drawn as a figure.
    content: |
      graph TD; A-->B;
---
A part can list more than Markdown. Each entry of `files` has a type that comes from its extension or from
`as`, and a code or text file joins the document as a listing, a picture as a figure. The project
[[#project]] lists the Markdown file [[#report]],
the code [[#blink]], the log [[#log]], and the diagram [[#flow]].

## The type of a file

| Type | Extensions | Result |
| --- | --- | --- |
| `code` | `.cs .c .cpp .h .hpp .py .ps1 .sh .vhd .vhdl .js .ts .sql` | Highlighted |
| `code` | Data shown as code: `.json .yaml .xml` | Highlighted |
| `text` | `.log .out` | A listing that is not highlighted |
| `figure` | Every picture kind, see [[markdown/figures]] | A figure |
| `markdown` | `.md .markdown .txt`, and any other extension | Parsed as Markdown, as before |

`as: markdown`, `as: code`, `as: text`, or `as: figure` overrides the extension (`{path: notes.cs, as: markdown}`). An
unknown `as` is a `PM0012` error. A pattern types each file that it matches by its own extension. The input files of
a Pandoc defaults file, and the files that you give on the command line, are always Markdown.

## Entries

An entry is a path, or a map with `path` and options. A listing and a figure are laid out like a fenced block with a
caption or an image on a line of its own: they make no heading, so the contents, the numbering, and the bookmarks
do not change.

- Code and text: `lines` (one-based ranges such as `"10-40,55"`), `caption`, `label` (`lst:name`, to refer to it with
  `@lst:name`), `line-numbers`, `start` (the first line number; turns the numbers on), `highlight` (line numbers as
  shown, such as `"2,4-5"`). Code also takes `language` (default: of the extension; it needs a language that
  [[markdown/code]] lists, or `text`).
- Figure: `caption`, `label` (`fig:name`), `width` (`50%`, `8cm`, `400px`), `alt` (default: the caption, then the file
  name), and `dpi` (36 to 1200, for a PDF, slide, or Visio page).

Numbers count the lines that are shown, from `start`. A file listed twice is an error; show two parts of one file with
fences (below).

## Including a file in a fence

A fence with `include="path"` shows a file as a listing, from the folder of the Markdown file, with the options of
a fence (`lines`, `caption`, `#lst:name`, `line-numbers`, `highlight`). It never parses the file, never recurses, and
needs no body.

## Diagnostics

A missing or refused file in the list is a `PM0012` error at the entry. A `lines` that is not a list of ranges, a range
past the end of the file (cut there), no line chosen (the whole file is shown), an unknown `language`, a bad `label`,
`width`, or `dpi`, and an option that the type does not take are `PM0012` warnings at the line of the option (errors
with strict mode). The same problems of a fence are `PM0053`. Every file is read through the file scope, so the file
access mode and the allowed roots apply, see [[files]]. Text files are read as UTF-8; one that is not valid UTF-8
or has a NUL or control character is `PM0055` (line and byte offset), at its entry.
