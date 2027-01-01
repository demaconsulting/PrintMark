---
title: Severity overrides
summary: 'Per-code levels, and how they combine with strict mode.'
tags:
  - diagnostics
  - hosting
see-also:
  - errors
  - errors/strict
  - errors/codes
  - project/schema
  - project/api
examples:
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that accepts a missing glyph as a warning and fails on a broken word in a table.
    content: |
      printmark: 1
      strict: true
      severity: {PM0035: warning, PM0027: error}
      metadata: {title: Handbook}
      files: [handbook.markdown]
  - name: handbook
    kind: source
    language: markdown
    save-as: handbook.markdown
    description: A document that raises no diagnostic of the codes that the project names.
    content: |
      # Handbook

      Nothing here needs an override.
  - name: host
    kind: snippet
    language: csharp
    save-as: overrides.cs
    description: The same two overrides for the load and every compilation of a project, set by the host.
    content: |
      var overrides = new ProjectOverrides
      {
          Strict = true,
          SeverityOverrides = new Dictionary<string, DiagnosticSeverity>
          {
              [DiagnosticCodes.MissingGlyph] = DiagnosticSeverity.Warning,
              [DiagnosticCodes.TableTooNarrow] = DiagnosticSeverity.Error
          }
      };
      var project = PrintMarkProject.Load(scope, "printmark.yaml", overrides);
---
An override sets the level of one code: `info`, `warning`, or `error`. The project [[#project]] names
two codes, and the host in [[#host]] sets the same two for a project it loads. The document
[[#handbook]] raises neither.

## Where to set it

- The `severity` key of a project file: a map of codes to the words `info`, `warning`, or `error` in lower case. It is
  content, so it may raise a code but may not lower one below the floor of the host's strict mode (see below).
- `ProjectOverrides.SeverityOverrides`: the host's choice for a loaded project; it applies to the diagnostics of the
  load and of every compilation of the project, and may set any code to any level.
- `CompileOptions.SeverityOverrides`: the host's choice for every result of that compiler, with or without a project.

For one code the last layer that names it wins: what the stage reports (with strict mode), then the project file,
then `ProjectOverrides`, then `CompileOptions`.

## Strict mode of the host is a floor

`ProjectOverrides.Strict` is the host's demand, and a project file cannot lower it. Under it the `severity` key of the
file can raise a code, but a code never goes below the level that strict mode gives it: `PM0006: info` in the file
leaves a broken link an error. The refused entry is reported once as the note `PM0057`, naming the code. A host that
wants the code lower says so with its own override: `Strict = true` with `[PM0006] = Info` gives Info. A project that
is strict by its own `strict: true` may lower its own codes. Without `Strict` in the host, a file may lower a code.

## How it combines with strict mode

A named code has that level on every diagnostic of the code, and it beats strict mode in both directions, for that
code only (for the project file, within the floor above). With strict mode on, `PM0035: warning` keeps a missing
glyph a warning, and `PM0027: error` fails on a broken word although strict mode alone would not. Every other code
follows strict mode as before. Only the level changes: the fallback (the `?` for a missing glyph, the broken word) is
still applied, and `Success` follows the final level. There is no level that hides a diagnostic: lower it to `info`
and filter.

## What is never lowered

An error of loading a project is never lowered, whatever is asked (a project file gets `PM0057` for trying): a project
with an error is not compiled, and the error may stand for a missing file or model. A warning of loading raised to an
error means the project has errors and is not compiled (compiling it throws). After the load, an error can be lowered
by the host: the file is still produced.

## Unknown codes

A host that names a code that is not in `DiagnosticCatalog` gets `ArgumentException` when the compiler is created or the
project is loaded, so that a typo does not silently do nothing. A project file may be written for another version, so a
code it names that this version does not define is a `PM0012` warning (an error in strict mode) and is ignored; a key
that is not a code, or a level that is not one of the three words, is a `PM0012` error.
