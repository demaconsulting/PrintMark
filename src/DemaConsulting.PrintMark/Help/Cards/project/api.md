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
  metadata, see [[metadata]]. A digit segment is a list index (see *List indexes in Meta*).
- `Strict`: `true` makes the project strict, see [[errors/strict]].
- `SeverityOverrides`: codes to levels; beats strict, see [[errors/severity]].
- `Output`: the output path, used as written, without fields.
- `OutputDirectory`: the folder for the file that the project's `output` names; see [[project/schema]].
- `ThemeFiles`: more theme files, applied after the themes of the project and below its `overrides`.
- `Themes`: themes that the host holds as text, a list of `ThemeSource` (`new ThemeSource(name, text)`, `FromStream`,
  `FromFile`, `FromHostFile`). They apply after `ThemeFiles` and below the `overrides` of the project. Its fonts and
  images are found in its `BaseFolder`, then on the resource path (or in its own `Resources` resolver, for assets held
  in memory). It can extend only `default`. A bad theme is a `PM0012` error of the load.
  `FromHostFile(host, path)` is a theme that the invoker chose: read through a host scope, it may extend files and
  reads its assets from its own folder only; a missing one is an error.

`ConfigurationFiles` lists the project and theme files that were read. To keep an output from
replacing a file the run read, give one `FileReadLog` to `ProjectOverrides.ReadLog` and `CompileOptions.ReadLog`, and
ask its `Contains(scope, path)`; `Compile(project, scope, path)` does so.

`CompileOptions` set what belongs to one compilation: page size, justification, heading numbers, the creation date,
the PDF/A level, whether the sources are attached, and `UseSystemFonts` (installed fonts for characters that no
other font has; off by default; see [[theme/typography]]). They win over the project and the
themes. Plain Markdown compiled without a project takes its themes in `CompileOptions.Themes`, below the page size,
justification, and numbering options; a project ignores them.

## Resources and memory

A project reads every file through its own scope: `PrintMarkProject.Load` takes a `Scope`, or a host scope for the
project file and a content scope for what it names. Plain Markdown sources read the files that the document names
through `CompileOptions.Resources`, which is any resolver of
DemaConsulting.FileScope: a `Scope` with its roots and link mode as the policy, or a `MemoryResources` that holds files
in memory. With the Markdown as `MarkdownSource` values, the resources in memory, and the PDF as a stream or bytes, no
file is read or written. A `MemoryResources`
on top of a scope (`memory.Overlay(scope)`) serves some files from memory and the rest from the scope.
`CompileOptions.ResourceLimits` bounds every resource (16 MiB each by default). See [[files]] for what a picture
may read.

## List indexes in Meta

The entries of `Meta` apply in the order of the dictionary, so an entry sees the result of those before it:

- An index inside an existing list sets that item or one of its fields: `revisions.1.version` is the version of the
  second revision.
- An index equal to the length of the list appends an item: with three revisions, `revisions.3.version` adds a fourth.
  Add the item first, then set its other fields (`revisions.3.date`).
- Index `0` where the key holds no list creates a list with one item, so `approver.0.name` needs no placeholder.
- A number on a map that has that key is just that map key.
- Any other index is refused: past the end of a list, into a text, a numeric key that a map does not have, a nonzero
  index where nothing exists, or a segment that is not a number on a list. The
  entry is ignored, an existing list or map is never changed, and the warning `PM0037` names the path and
  the reason. It is an error in strict mode. A path without an index sets or creates map keys.

## Results and errors

`Load` and `LoadFiles` never throw for the contents of a file: every problem is a diagnostic. Check `HasErrors` before
compiling, which throws `InvalidOperationException` otherwise. The result has the diagnostics of the load, then those
of the compilation, see [[errors]]; match on `Code` with the `DiagnosticCodes` constants (`DiagnosticCatalog`
describes each). Without a path, `Compile` writes to the project's resolved output path, and fails when it has none.

## Cancellation and progress

Overloads add a `CancellationToken` (`Load(scope, path, null, token)`, `Compile(sources, stream, null, token)`) and an
`IProgress<CompileProgress>`; the earlier signatures stay. A cancelled call throws `OperationCanceledException` and
writes nothing. A `Progress<T>` handler runs later, so pass a synchronous `IProgress<T>` to cancel at an exact boundary.
