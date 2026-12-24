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
The library never touches the file system by itself. Every file that it reads or writes goes through a `Scope` of
DemaConsulting.FileScope that the host creates and owns, so the host decides the base folder, the way links are treated,
and the allowed roots. The snippet [[#open]] uses `Scope.Trusted`, which follows links like a
command-line tool; `Scope.Create` gives a boundary with the link modes `follow`, `within` (a link must stay inside an
allowed root), and `block` (no links at all). A host that compiles plain sources can give a resolver instead of a
scope (see *Content resolver*), for example files held in memory.

## Where paths start

A relative path resolves against the base folder of the scope, not the working folder of the process. Inside a
project, paths are relative to the folder of the project file, and `${.}` is the folder of the file that holds the path.
A Pandoc defaults file is the exception: its paths start at the base folder of the scope, see [[project/pandoc]].

## Finding files

- Markdown files and metadata files: as named in the project.
- Images of a figure: the folder of the Markdown file, then each folder of `resource-path`, then the path as
  written. The project [[#project]] finds the picture [[#gate]] of [[#visit]] in
  `assets`. The search goes on past a missing file and stops at the first file that the scope refuses; the message
  of `PM0024` gives the reason.
- Fonts and images of a theme: the folder of the theme file, then `resource-path`.
- Plain sources compiled without a project read the files that they name through the resolver in the compiler options
  (`Resources`); without one, no file is readable.

## Content resolver

A resolver is the one policy for every file that a document names: pictures, the data file of a Vega-Lite chart, a
file that an SVG links to or a diagram includes, linked files, and the fonts and images of a theme. A scope is a
resolver, with its roots and link mode as the policy. A host can also hold files in memory (`MemoryResources`), so
that a document is compiled with no file at all: the Markdown as named text, the resources in memory, and the PDF as
a stream or bytes. To serve some files from memory and the rest from a scope, the memory goes first
(`memory.Overlay(scope)`); with the scope first, its refusal of a rooted path is final. Every file is limited
(16 MiB by default). A project reads every file through its own scope.

## What a picture may read

A diagram (Mermaid, PlantUML, or Vega-Lite) is written into the PDF file as vector graphics, in memory: no temporary
folder and no file is made. A picture reads another file only through the resolver, starting at the folder of the
picture (of the Markdown file for a diagram in a fence): the data file of a chart, a file that a PlantUML diagram
includes, and a file that an SVG links to. The scope is the policy, as for an image: a scope that confines file access
(`within`, `block`) refuses a file outside the allowed roots, and `Scope.Trusted` reads any readable file.

A chart or diagram whose data or include is refused is `PM0026` with the reason, and its source is shown as code. A
link of a picture that is refused is `PM0024`, and the picture is drawn without it. An SVG that links to a picture is
still drawn as pixels (`PM0038`), also when the link is read. A loaded project can be compiled by several threads at
once, because every compilation keeps its own pictures.

## Writing

The compiler writes the PDF file through the scope, completely or not at all, so an existing file is replaced only by a
finished one. The `output` key of a project is refused (`PM0012`) when it names an input Markdown file, whatever the
spelling of the path. A path that the host passes to the compiler is used as written, so the host must choose one that
is not a source, project, or theme file; the command-line tool of PrintMark makes that check for its own runs.
Remote addresses are never fetched.

## Diagnostics

A file that cannot be read is a `PM0012` error (project, metadata, theme) or `PM0024` (a figure image).
See [[errors]].
