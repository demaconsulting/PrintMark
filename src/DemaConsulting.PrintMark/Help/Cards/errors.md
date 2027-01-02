---
title: Diagnostics
summary: How problems are reported, what the severities mean, and where to look first.
tags:
  - diagnostics
  - hosting
children:
  - codes
  - strict
  - severity
see-also:
  - project
  - markdown
  - limits
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A project that is strict, so every problem it could report while loading is an error.
    content: |
      printmark: 1
      strict: true
      metadata: {title: Release Notes}
      files: [notes.markdown]
  - name: notes
    kind: source
    language: markdown
    save-as: notes.markdown
    description: A document that compiles without any diagnostic.
    content: |
      # Release notes

      Nothing is reported for this document.
  - name: report
    kind: snippet
    language: csharp
    save-as: report.cs
    description: Compile a project and print every diagnostic with its code, file, and line.
    content: |
      using var scope = Scope.Trusted();
      var project = PrintMarkProject.Load(scope, "printmark.yaml");
      var compiler = new PrintMarkCompiler();
      if (!project.HasErrors)
      {
          var pdf = compiler.Compile(project, out var result);
          foreach (var d in result.Diagnostics)
          {
              Console.WriteLine($"{d.Severity} {d.Source}:{d.Line}: {d.Code}: {d.Message}");
          }
      }
---
The compiler reports problems as `Diagnostic` values, never as exceptions for the contents of a file. A diagnostic
has a `Severity`, a `Code` (`PM` and four digits, see [[errors/codes]]), a `Message` that says what is wrong and
how to fix it, and the `Source` file and `Line` when they are known. The result of a compilation,
`CompileResult`, lists the diagnostics of the project load first and then those of the compilation, and its
`Success` is true when none is an Error. The snippet [[#report]] prints them; a document that compiles cleanly,
such as [[#project]] with [[#notes]], has none.

## Severities

- **Info**: something was decided for you, such as a fixed date or an empty contents page. It never fails a build.
- **Warning**: the output is written, but something was replaced or left out, such as an unresolved link or an
  HTML block.
- **Error**: the project is not compiled, or the document is written without the feature that failed.

## What throws

Markdown never throws: an unsupported construct becomes readable text and a warning. Loading a project never throws for
the contents of a file. Compiling a project that has errors throws `InvalidOperationException`, so check `HasErrors`
after loading. A wrong argument (a blank title, a language that is no tag, an undefined enum value) throws
`ArgumentException` or `ArgumentOutOfRangeException` when the compiler is created.

## Where to look

Read the message first: it names the file and the line. `PM0012` is a wrong value in a project, metadata, or theme, and
`PM0013` is an unknown key. A document that must have working links, no ignored keys, and a valid PDF/A claim is
compiled in strict mode, see [[errors/strict]]. The limits behind some codes are in [[limits]].
