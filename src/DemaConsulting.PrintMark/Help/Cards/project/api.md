---
title: Loading and compiling
summary: Load a project or plain Markdown files from code and compile them, with the overrides a host sets.
tags:
  - hosting
  - project
see-also:
  - project/schema
  - errors
  - files
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project with the one part of the short form; the host loads it with its own overrides.
    content: |
      printmark: 1
      files: [notes.markdown]
  - name: notes
    kind: source
    language: markdown
    save-as: notes.markdown
    description: The Markdown file of the project.
    content: |
      # Notes

      The short form of a project names only its files.
  - name: compile
    kind: snippet
    language: csharp
    save-as: compile.cs
    description: Load a project with overrides, stop on errors, and compile it to a file.
    content: |
      using var scope = Scope.Trusted();
      var overrides = new ProjectOverrides { Strict = true, Title = "Release Notes", Output = "out/notes.pdf" };
      var project = PrintMarkProject.Load(scope, "printmark.yaml", overrides);
      if (!project.HasErrors)
      {
          var result = new PrintMarkCompiler().Compile(project, scope);
          Console.WriteLine($"{result.PageCount} pages, success: {result.Success}");
      }
---
A host loads a project with `PrintMarkProject.Load(scope, path, overrides)`, or builds one from plain Markdown files
with `PrintMarkProject.LoadFiles(scope, files, overrides)`, and compiles it with `PrintMarkCompiler.Compile`. The
snippet [[#compile]] does both for the project [[#project]] and its file [[#notes]].

## Overrides

`ProjectOverrides` carry what a host sets above the project file:

- `Title`, `Author`, and `Meta` (metadata values by dotted path such as `author.0.name`): the highest level of the
  metadata, see [[metadata]].
- `Strict`: `true` makes the project strict, see [[errors/strict]].
- `Output`: the output path, used as written, without fields.
- `ThemeFiles`: more theme files, applied after the themes of the project and below its `overrides`.
- `Themes`: themes that the host holds as text, a list of `ThemeSource` (`new ThemeSource(name, text)`, or
  `ThemeSource.FromStream` and `ThemeSource.FromFile`). They apply after `ThemeFiles` and below the `overrides` of the
  project. A theme source works as a theme file in its `BaseFolder`: its fonts and images are found there, then on the
  resource path, through the scope. It can extend only `default`. A bad theme is a `PM0012` error of the load, and it is
  not attached when the project attaches its files.

`CompileOptions` set what belongs to one compilation: page size, justification, heading numbers, the creation date,
the PDF/A level, and whether the sources are attached. They win over the project and the themes. Plain Markdown that is
compiled without a project takes its themes in `CompileOptions.Themes`, with the same `ThemeSource` type, layered
between the built-in theme and the page size, justification, and numbering options; a project does not use
`CompileOptions.Themes`.

## Results and errors

`Load` and `LoadFiles` never throw for the contents of a file: every problem is a diagnostic of the project. Check
`HasErrors` before compiling, because compiling a project that has errors throws `InvalidOperationException`. A blank
path, an empty list of files, or a null argument throws `ArgumentException` or `ArgumentNullException`. The result
carries the diagnostics of the load first and then those of the compilation, see [[errors]]. Without a path
argument, `Compile` writes to the resolved output path of the project, and fails when there is none.
