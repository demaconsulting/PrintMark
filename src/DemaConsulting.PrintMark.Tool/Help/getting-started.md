---
title: Getting started
summary: Install the tool, compile a first PDF file, and find the other topics.
aliases:
  - start
  - quickstart
  - examples
tags:
  - hosting
order: 1
see-also:
  - command-line
  - self-validation
  - project
  - markdown
  - theme
  - errors
examples:
  - name: install-local
    kind: snippet
    language: shell
    save-as: install-local.sh
    description: Add the tool to the tool manifest of a repository.
    content: |
      dotnet new tool-manifest
      dotnet tool install --local DemaConsulting.PrintMark.Tool
  - name: ci-steps
    kind: snippet
    language: yaml
    save-as: ci-steps.yaml
    description: GitHub Actions steps that set up .NET and compile a document.
    content: |
      - name: Check out the repository
        uses: actions/checkout@v4
      - name: Set up .NET 10
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 10.x
      - name: Restore the local .NET tools
        run: dotnet tool restore
      - name: Compile the document
        run: dotnet tool run {{tool}} README.md docs/guide.md --output guide.pdf --title "Guide"
  - name: version
    kind: command
    language: shell
    description: Print the version and exit.
    content: '{{tool}} --version'
  - name: validate
    kind: command
    language: shell
    description: Run the built-in self-tests. Exits 0 when every test passes.
    content: '{{tool}} --validate'
    expect: 'Failed: 0'
  - name: compile
    kind: command
    language: shell
    description: Compile a Markdown file into a PDF file.
    content: '{{tool}} guide.md --output guide.pdf'
  - name: project-file
    kind: snippet
    language: yaml
    save-as: printmark.yaml
    description: A project with a cover, a contents page, and two Markdown files; it needs no theme file.
    content: |
      printmark: 1
      output: guide.pdf
      metadata:
        title: Gateway Guide
        author: A. Writer
      parts:
        - {id: cover, kind: cover}
        - {id: contents, kind: toc, title: Contents, depth: 2, start: next}
        - {id: guide, files: [intro.md, usage.md], start: next}
  - name: project
    kind: snippet
    language: shell
    save-as: build-project.sh
    description: Build the project. Its paths are relative to the project folder, and it names the output file.
    content: '{{tool}} --project printmark.yaml'
  - name: themed
    kind: snippet
    language: shell
    save-as: build-themed.sh
    description: Add a theme file, embed the sources, write PDF/A-3u, and make project warnings errors.
    content: '{{tool}} --project printmark.yaml --theme brand.theme.yaml --pdfa a3u --attach-sources --strict -o build/guide.pdf'
  - name: topic
    kind: command
    language: shell
    description: Print a help topic, here the list of options.
    content: '{{tool}} help command-line'
    expect: '--validate'
---
{{tool}} {{version}} is a .NET tool. It reads the Markdown files that you name and writes the PDF file that `--output`
names (or a project names in the `--output-dir` folder), creating its folder, apart from a temporary folder that
`--validate` uses. It needs no other program and no network.

1. **Install it.** The tool needs the .NET 10 SDK or later. For a repository or CI, install it as a local
   tool. Run the commands that [[#install-local]] prints once, without `dotnet new tool-manifest` when
   `.config/dotnet-tools.json` exists, and commit that file. In GitHub Actions, copy the steps that
   [[#ci-steps]] prints. They set up .NET 10 with `actions/setup-dotnet`, run `dotnet tool restore`, and
   then compile a document with `dotnet tool run {{tool}}`. For one machine, install it globally and run it as
   `{{tool}}`:

   ```bash
   dotnet tool install -g DemaConsulting.PrintMark.Tool
   ```

2. **Check it.** The command that [[#version]] prints shows the version. The command from [[#validate]]
   runs the built-in self-tests, which include compiling a small document, and exits 0 when all pass; see
   [[self-validation]].
3. **Compile a document.** The command that [[#compile]] prints turns `guide.md` into `guide.pdf`, a tagged
   PDF file with embedded fonts, page numbers in the footer, and the title in the header. Name several
   Markdown files to join them in the order given.
4. **Build a project.** For a document with a cover, a contents page, and its own look, write a project file
   ([[#project-file]]) that sets the metadata and lists the `parts`: `cover`, `toc`, `list-of-tables`,
   `list-of-figures`, `revisions`, `signatories`, and parts of Markdown `files`. A theme file (`theme: [file]` or
   `--theme`) defines the page templates with headers, footers, and fields such as `{title}` and `{page}`, the
   layers, and the styles; its `constants` are fixed texts that fields read as `{theme.name}`. The command that
   [[#project]] prints builds it, and the one that [[#themed]] prints adds a
   theme and more options. A Pandoc defaults file also works as a project. The look of the pages is the topic
   [[theme]].
5. **Learn the options.** [[command-line]] lists every option, the diagnostics, and how to make the output
   reproducible. The topics about the files that you write are [[project]] (and its parts, keys, and Pandoc import),
   [[metadata]], [[markdown]], [[navigation]], [[theme]], [[signatures]], [[revisions]], [[attachments]], [[pdfa]], and
   [[errors]] with the list of every diagnostic code in [[errors/codes]].

Print any help topic with `{{tool}} help <topic>`, as in the command that [[#topic]] prints. Add
`--search <words>` to find a topic, and `--json` to get any help answer as JSON.
