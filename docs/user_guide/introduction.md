# Introduction

PrintMark turns Markdown files into print-ready, tagged PDF documents. A *project file* names the Markdown files and
lays them out as parts: a cover, a table of contents, chapters, a revision history, and signature blocks. A *theme* file
sets the fonts, colors, page sizes, headers, footers, and cover design. The `printmark` command-line tool and the
`DemaConsulting.PrintMark` library do the same work, in pure C#, so a documentation build needs no Pandoc, no headless
browser, and no WeasyPrint.

The diagram below shows how the tool, or your own application, calls the library: Markdown files, a project file, theme
files, and options go in, and a tagged PDF file, optional PDF/A identification and attachments, the page count, and
diagnostics come out. The Compiler runs the Project, Markdown parser, layout, and rendering stages in order, supported
by Navigation and Theming, and they are built on Markdig, YamlDotNet, the DemaConsulting.Fonts packages,
DemaConsulting.PdfKit,
DemaConsulting.FileScope, and DemaConsulting.CanvasNet.

![Architecture of PrintMark: the printmark tool or an application calls the Compiler of the library, which takes
Markdown files, a project file, theme files, and options and runs the Project, MarkdownParser, Layout, and Rendering
stages in order, supported by Navigation and Theming, to produce a tagged PDF file, optional PDF/A-3 identification and
attachments, the page count, and diagnostics; Markdig, YamlDotNet, the Fonts packages, PdfKit, FileScope, and
CanvasNet are the runtime dependencies](architecture.svg)

## Purpose

This document is the user guide for PrintMark. It explains how to install the `printmark` tool and the
`DemaConsulting.PrintMark` library, how to describe a document with a project file and a theme, which Markdown
constructs are rendered and how, and how to read the diagnostics that PrintMark reports. It is a reference for what
PrintMark does today: every option, key, and default that it lists is read by the current release.

## Scope

This user guide covers:

- Installation of the tool and the library, and the first document
- Command-line usage, options, built-in help, self-validation, and exit codes
- Project files: parts, page runs, output names, metadata, resource paths, and imported Pandoc defaults files
- Metadata, fields, paths, and the file access policy that protects a build
- The Markdown constructs that are rendered: text, lists, tables, figures, diagrams, code, admonitions, and links
- Navigation: tables of contents, lists of figures and tables, bookmarks, and links between files
- Themes: palette, fonts, typography, styles, and page templates with headers, footers, layers, and covers, taught step
  by step with a picture of each result
- Signature blocks, the revision history, attachments, PDF/A, accessibility, and reproducible output
- Library usage with examples, including error handling
- The diagnostics and their codes

It does not describe the internal design of PrintMark, which the design documents cover, or the requirements and the
verification of the tool, which the requirements and verification documents cover.

## How This Guide Is Organized

Read *Getting Started* first. The remaining chapters are references that you can read in any order:

| Chapter | Use it to |
| ------------------------------------------ | ---------------------------------------------------------------------- |
| *Command-Line Reference* | Run the tool, pick every option, and read its exit codes |
| *Project Files* | Describe a document with parts, runs, metadata, and attachments |
| *Importing Pandoc Defaults Files* | Build an existing Pandoc `definition.yaml` and `title.txt` unchanged |
| *Paths and File Access* | Understand where each path starts and limit what a build may touch |
| *Metadata and Fields* | Set document values and print them in headers, footers, and covers |
| *Writing Markdown* | Know which Markdown renders, and how to write figures, code, and notes |
| *Links, Contents, and Bookmarks* | Link between files, and generate contents pages and bookmarks |
| *Theme Tutorial* | Build a theme step by step, and see the page that each step produces |
| *Themes* | Change fonts, colors, and the look of every kind of block |
| *Page Templates and Numbering* | Design pages, headers, footers, covers, and page numbers |
| *Signatories, Revisions, and Attachments* | Add signature blocks, a revision history, and embedded files |
| *PDF Output* | Check accessibility, PDF/A, reproducibility, and fonts |
| *Library Usage* | Call PrintMark from C# |
| *Diagnostics* | Look up a code that PrintMark reported |

The pictures of the *Theme Tutorial* and of the settings galleries in the theme chapters are made by the documentation
build, not drawn by hand: each one is a page of a small example project in `docs/user_guide/figures/` that the same
PrintMark, which builds this guide, compiles first, so a picture always shows what that version of PrintMark does. The
page and layer anatomy diagrams of *Page Templates and Numbering* are the exception: they are maintained SVG schematics.

The tool and the library also carry this knowledge as built-in help cards, which people and AI agents can read without
this guide: `printmark help` lists the topics (`project`, `metadata`, `markdown`, `theme`, `errors`, and more), and
`PrintMarkHelp` serves the same cards from the library (see *Library Usage*). *Working with an AI Agent* shows how an
agent uses them.

## References

- [REF-1] Continuous Compliance Methodology (<https://github.com/demaconsulting/ContinuousCompliance>)
- [REF-2] CommonMark Specification (<https://spec.commonmark.org>)
- [REF-3] Liberation Fonts (<https://github.com/liberationfonts/liberation-fonts>), Noto Fonts
  (<https://github.com/notofonts>), and Montserrat (<https://github.com/JulietaUla/Montserrat>)
- [REF-4] ISO 19005-3, Document management, Electronic document file format for long-term preservation, Part 3
- [REF-5] ISO 14289-1, Document management applications, PDF/UA-1

# Getting Started

## Installation

PrintMark needs .NET 10 or later. It is tested on .NET 10 and .NET 11 on Windows, Linux, and macOS.

Install the `printmark` command-line tool globally with the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.PrintMark.Tool
```

To pin the tool to one repository or to a CI pipeline, install it as a local tool instead, and commit the tool manifest:

```bash
dotnet new tool-manifest
dotnet tool install --local DemaConsulting.PrintMark.Tool
dotnet tool restore
dotnet tool run printmark --version
```

A local tool is started with `dotnet tool run printmark`; the examples in this guide write `printmark`, as for a global
tool.
To call PrintMark from your own application, add the library to a project:

```bash
dotnet add package DemaConsulting.PrintMark
```

The library depends on Markdig, DemaConsulting.PdfKit, DemaConsulting.FileScope, and DemaConsulting.CanvasNet, which
NuGet restores with it. The tool and the library need no other program and no network.

## Compile a Markdown File

Name the Markdown files to compile and the PDF file to write:

```bash
printmark guide.md --output guide.pdf
```

The tool prints its banner and the result:

```text
PrintMark version x.y.z
Copyright (c) DEMA Consulting

Wrote guide.pdf (12 pages)
```

The result is a tagged PDF file with embedded fonts, a running title in the header, and "Page N of M" in the footer.
Name several Markdown files to join them in the order given:

```bash
printmark intro.md usage.md reference.md -o manual.pdf --title "User Manual" --page-size a4 --number-headings
```

## Compile a Project

A document with a cover, a contents page, a revision history, or signature blocks needs a project file. Create
`printmark.yaml` next to the Markdown files:

```yaml
---
printmark: 1
output: manual.pdf
language: en-US
metadata:
  title: Widget Manual
  subtitle: Installing and servicing the widget
  author: Pat Writer
  docnumber: WM-001
  version: "1.0"
  date: 2026-03-01
heading-numbers: {enabled: true, depth: 3}
parts:
  - {id: contents, kind: toc, title: Contents, depth: 2}
  - {id: manual, files: [intro.md, usage.md], start: next}
```

Compile it by naming the project file. The output is written relative to the project folder:

```bash
printmark printmark.yaml
```

The contents page lists the headings up to the depth that you set, and the manual starts on a new page. Add a `theme`
key to change the look, add a `cover` part with a page template that has layers to get a cover page, see *Page
Templates and Numbering*, and see *Project Files* for every key.

## Check the Tool

`printmark --validate` compiles a built-in sample document, checks the result, and exits `0` when every self-test
passes. It is the quickest way to prove that the installed tool works on a machine. See *Self-Validation* in the
*Command-Line Reference* chapter.

## Working with an AI Agent

An AI agent can write and fix PrintMark documents from the built-in help alone, because the cards hold every key with a
working example. The agent reads them with the installed tool: `dotnet printmark help` when PrintMark is a local
tool (after `dotnet tool restore`), or `printmark help` when it is a global tool. These commands find the card for a
task:

```bash
printmark help --all
printmark help --tag theme
printmark help --search "header footer"
printmark help theme/header-footer --examples
```

`--all` lists every card, `--tag` lists the cards with a tag, `--search` finds a card by words, and `--examples` prints
the examples of a card. Every key of a theme is documented in the `theme` cards, and most of the examples compile; the
ones that need font or picture files, or that exclude each other, are checked by binding them as a theme. The repository
of PrintMark holds an agent skill, `.github/skills/printmark/SKILL.md`, that teaches an agent how to detect the tool,
find the right card, compile with `--strict`, and fix a diagnostic. To use it in another repository, copy the folder
`.github/skills/printmark/` into the skills folder of that repository; the skill points to the help instead of repeating
it, so it stays correct as the tool changes.

# Continuous Compliance

PrintMark follows the
[Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance) methodology, which ensures
compliance evidence is generated automatically on every CI run.

## Key Practices

- **Requirements Traceability**: Every requirement is linked to passing tests, and a trace matrix is
  auto-generated on each release
- **Linting Enforcement**: LintMark, TextLint, and YamlLint are enforced before any build proceeds
- **Automated Audit Documentation**: Each release ships with generated requirements, justifications,
  trace matrix, and quality reports
- **CodeQL and SonarCloud**: Security and quality analysis runs on every build
- **Continuous Integration**: GitHub Actions workflows run the quality checks, builds, and xUnit v3 tests
  on Windows, Linux, and macOS, and test the installed tool on each of them
- **Documents Built by PrintMark**: The build notes, the design, the verification, the requirements, and this
  user guide are compiled by PrintMark itself, with project files and a shared theme
