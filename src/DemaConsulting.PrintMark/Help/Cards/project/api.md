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
  metadata, see [[metadata]]. A segment of digits is a list index; see *List indexes in Meta* below.
- `Strict`: `true` makes the project strict, see [[errors/strict]].
- `Output`: the output path, used as written, without fields.
- `ThemeFiles`: more theme files, applied after the themes of the project and below its `overrides`.
- `Themes`: themes that the host holds as text, a list of `ThemeSource` (`new ThemeSource(name, text)`, or
  `FromStream`, `FromFile`, and `FromHostFile`). They apply after `ThemeFiles` and below the `overrides` of the
  project. A theme source works as a theme file in its `BaseFolder`: its fonts and images are found there, then on the
  resource path, through the scope (or its own `Resources` resolver, for assets held in memory). It can extend only
  `default`. A bad theme is a `PM0012` error of the load, and one with no file is not attached with the project files.
  `FromHostFile(host, path)` is a theme that the invoker chose: read through a host scope, it may extend files and
  reads its assets from its own folder only; one it lacks is an error, never taken from the content.

`ConfigurationFiles` of a loaded project lists the project, theme, and extended theme files that were read; never
write the output over one.

`CompileOptions` set what belongs to one compilation: page size, justification, heading numbers, the creation date,
the PDF/A level, whether the sources are attached, and `UseSystemFonts` (installed fonts as the last resort for
characters that no bundled font has; off by default, and not a project key because the machine is the host's business;
see [[theme/typography]]). They win over the project and the themes. Plain Markdown that is
compiled without a project takes its themes in `CompileOptions.Themes`, layered between the built-in theme and the page
size, justification, and numbering options; a project does not use `CompileOptions.Themes`.

## Resources and memory

A project reads every file through its own scope: `PrintMarkProject.Load` takes a `Scope`, or a host scope for the
project file and a content scope for what it names. Plain Markdown sources read the files that the document names
(pictures, chart data, SVG links, linked files) through `CompileOptions.Resources`, which is any resolver of
DemaConsulting.FileScope: a `Scope` with its roots and link mode as the policy, or a `MemoryResources` that holds files
in memory. With the Markdown as `MarkdownSource` values (`MarkdownSource.FromResource` reads one through a
resolver), the resources in memory, and the PDF as a stream or bytes, no file is read or written. A `MemoryResources`
on top of a scope (`memory.Overlay(scope)`) serves some files from memory and the rest from the scope.
`CompileOptions.ResourceLimits` bounds every resource (16 MiB each by default). `CompileOptions.ImageScope` is
superseded by `Resources`. See [[files]] for what a picture may read.

## List indexes in Meta

The entries of `Meta` apply one by one in the order of the dictionary, so an entry sees the result of those before it:

- An index inside an existing list sets that item or one of its fields: `revisions.1.version` is the version of the
  second revision.
- An index equal to the length of the list appends an item: with three revisions, `revisions.3.version` adds a fourth.
  Add the item first, then set its other fields (`revisions.3.date`).
- Index `0` where the key holds no list creates a list with one item, so `approver.0.name` needs no placeholder.
- A number on a map that already has that key is just that map key and works as it always did
  (`versions.1.name` where `versions` has the key `1`).
- Any other index is refused: past the end of a list, into a text, a numeric key that a map does not have (an index
  never creates a map key), a nonzero index where nothing exists, or a segment that is not a number on a list. The
  entry is ignored, an existing list or map is never replaced or changed, and the warning `PM0037` names the path and
  the reason. It is an error in strict mode.

A path without an index sets or creates map keys.

## Results and errors

`Load` and `LoadFiles` never throw for the contents of a file: every problem is a diagnostic of the project. Check
`HasErrors` before compiling, because compiling a project that has errors throws `InvalidOperationException`. A blank
path, an empty list of files, or a null argument throws `ArgumentException` or `ArgumentNullException`. The result
carries the diagnostics of the load first and then those of the compilation, see [[errors]]. Without a path
argument, `Compile` writes to the resolved output path of the project, and fails when there is none.
