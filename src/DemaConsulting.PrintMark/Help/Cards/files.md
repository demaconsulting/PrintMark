---
title: Files and file access
summary: Read and write files through a scope; find projects, themes, and images.
tags:
  - authoring
  - file-access
  - hosting
see-also:
  - project/schema
  - markdown/figures
  - errors
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project that looks for images in the folder assets after the folder of the Markdown file.
    content: |
      printmark: 1
      strict: true
      resource-path: [assets]
      metadata: {title: Site Visit}
      files: [visit.markdown]
  - name: visit
    kind: source
    language: markdown
    save-as: visit.markdown
    description: A document whose image is found through resource-path.
    content: |
      # Site visit

      ![The entrance gate](gate.svg){width=30%}
  - name: gate
    kind: source
    language: xml
    save-as: assets/gate.svg
    description: The picture, which sits in the folder assets.
    content: |
      <svg xmlns="http://www.w3.org/2000/svg" width="80" height="40" viewBox="0 0 80 40">
        <rect x="4" y="4" width="72" height="32" fill="#eee" stroke="#333"/>
      </svg>
  - name: open
    kind: snippet
    language: csharp
    save-as: open.cs
    description: Open a scope that follows links like a command-line tool, and compile a project through it.
    content: |
      using var scope = Scope.Trusted("C:/work/docs");
      var project = PrintMarkProject.Load(scope, "printmark.yaml");
      var result = new PrintMarkCompiler().Compile(project, scope, "out/document.pdf");
---
The library never touches the file system by itself, with one exception for diagrams (see below). Every file
that it reads or writes goes through a `Scope` of DemaConsulting.FileScope that the host creates and owns, so
the host decides the base folder, the way links are treated, and the allowed roots. The snippet [[#open]] uses
`Scope.Trusted`, which follows links like a command-line tool; `Scope.Create` gives a boundary with the link
modes `follow`, `within` (a link must stay inside an allowed root), and `block` (no links at all).

## Where paths start

A relative path resolves against the base folder of the scope, not the working folder of the process. Inside a
project, paths are relative to the folder of the project file, and `${.}` is the folder of the file that holds the path.
A Pandoc defaults file is the exception: its paths start at the base folder of the scope, see [[project/pandoc]].

## Finding files

- Markdown files and metadata files: as named in the project.
- Images of a figure: the folder of the Markdown file, then each folder of `resource-path`, then the path as
  written. The project [[#project]] finds the picture [[#gate]] of [[#visit]] in `assets`.
- Fonts and images of a theme: the folder of the theme file, then `resource-path`.
- When plain sources are compiled without a project, figure images are read only through the image scope that the host
  sets in the compiler options; without one, no image file is readable.

## The one file the library makes

A diagram (Mermaid, PlantUML, or Vega-Lite) is written into the PDF file as vector graphics with real text. To do that,
the library creates a private temporary folder, lets the diagram renderer work only inside it, and deletes it at once;
the diagram renderer can read no other file. The folder is part of the tool, not content of the document, so the library
always has access to it, whatever the scope: with no scope, a scope that enforces roots (the `within` and `block`
modes), or `Scope.Trusted`, a diagram is a vector drawing. The scope is not consulted and not widened. Only a folder
that cannot be made or written gives pixels, with the warning `PM0038` (an error in a strict project) that says why.
An SVG file needs no folder, because it is read through the scope, so it is a vector drawing with any scope.

A picture never makes the library read another file of its own choice. An SVG that links to an image or uses another
file and the file that a PlantUML diagram includes are not loaded, whatever the scope (none, one that confines file
access, or `Scope.Trusted`), also when the file is inside an allowed root; a diagram that needs such a file is reported
as `PM0026`. The one exception is the data file of a Vega-Lite chart (`"data": {"url": "data.csv"}`): a relative
address starts at the folder of the chart (the Markdown file for a fence), and the file is loaded only where the scope
allows it, anywhere with a trusted scope and inside the roots with a scope that confines file access; a file that the
scope refuses is `PM0026` with a message that names the confinement, an error in a strict project. Put everything else
that a picture shows into the picture itself. A loaded project can be compiled by several threads at once, because every
compilation keeps its own pictures.

## Writing

The compiler writes the PDF file through the scope, completely or not at all, so an existing file is replaced only by a
finished one. The `output` key of a project is refused (`PM0012`) when it names an input Markdown file, whatever the
spelling of the path. A path that the host passes to the compiler is used as written, so the host must choose one that
is not a source, project, or theme file; the command-line tool of PrintMark makes that check for its own runs.
Remote addresses are never fetched.

## Diagnostics

A file that cannot be read is a `PM0012` error (project, metadata, theme) or `PM0024` (a figure image).
See [[errors]].
