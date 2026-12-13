# Introduction

This document provides the verification design for PrintMark, a .NET library that compiles Markdown into print-ready,
tagged PDF documents.

## Purpose

The purpose of this document is to serve as the verification design entry point and document how
requirements will be tested across all software items in the PrintMark system. This
documentation enables formal review by mapping every requirement to named test scenarios, supports
compliance auditing by providing clear traceability from requirements through verification design
to tests, and ensures test completeness can be assessed without reading implementation code.

This document is intended for:

- Software developers implementing and maintaining tests
- Code reviewers validating test completeness against requirements
- Compliance auditors tracing requirements through verification design to tests
- Quality assurance teams validating test coverage and scenario adequacy

## Scope

This document covers the verification design for the PrintMark system and its
constituent software items, specifically:

- **PrintMarkLibrary (System)** — The .NET library that compiles Markdown into print-ready, tagged PDF documents
- **Compiler (Unit)** — The public entry point, its options and result, and the public input and report types
- **MarkdownParser (Unit)** — Turns Markdown sources into the document model, with fallbacks and diagnostics
- **DocumentModel (Unit)** — The format-independent document description
- **Theming (Subsystem)** — Page geometry and appearance, with the **Theme** and **BuiltInTheme** units
- **Layout (Subsystem)** — Document and theme to pages of positioned content, with the **FontLibrary**,
  **LineBreaker**, **BlockLayouter**, **Paginator**, and **PageLayout** units
- **Rendering (Subsystem)** — Pages of positioned content to a tagged PDF file, with the **PdfRenderer** and
  **StructureTagger** units

The following runtime OTS items and Shared Packages are also covered; they ship with the library:

- **Markdig** — Markdown parser
- **Liberation Fonts** — bundled typefaces, embedded in the output
- **PdfKit** (Shared Package) — PDF writing and font embedding

The following OTS items are also covered. All of them are OTS tools that build, test, and
document the library but never ship with it:

- **ApiMark** — Markdown API reference generation tool
- **BuildMark** — build-notes documentation tool
- **CanvasNet** — Pandoc-filter diagram rendering tool
- **FileAssert** — document assertion tool
- **LintMark** — Markdown lint and auto-fix tool
- **Pandoc** — Markdown-to-HTML conversion tool
- **ReqStream** — requirements traceability tool
- **ReviewMark** — file review enforcement tool
- **SarifMark** — SARIF report conversion tool
- **SonarMark** — SonarCloud quality report tool
- **SonarScanner** — SonarCloud analysis submission tool
- **SysML2Tools** — architecture model lint and diagram rendering tool
- **TextLint** — spell-checking tool
- **VersionMark** — tool-version documentation tool
- **WeasyPrint** — HTML-to-PDF conversion tool
- **xUnit** — unit-testing framework
- **YamlLint** — YAML lint and auto-fix tool

This verification documentation covers the same software items as the design documentation.

Version applicability: This verification design applies to all versions of the PrintMark.

The following topics are explicitly excluded from this verification documentation:

- Build pipeline and CI/CD process testing
- Infrastructure and hosting environment testing

## Companion Artifact Structure

Each software item covered by this document has corresponding artifacts in parallel directory
trees. In-house items have artifacts in these parallel locations:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/{System}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/{System}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

OTS tools have parallel artifacts in:

- Requirements: `docs/reqstream/ots/tools/{tool-name}.yaml` (kebab-case)
- Verification: `docs/verification/ots/tools/{tool-name}.md` (kebab-case)
- SysML2 model: `docs/sysml2/model/tools.sysml` (one `part` of the `Toolchain` per tool)

Runtime OTS items and Shared Packages have parallel artifacts in:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml` and `docs/reqstream/shared/{package-name}.yaml` (kebab-case)
- Verification: `docs/verification/ots/{ots-name}.md` and `docs/verification/shared/{package-name}.md` (kebab-case)
- Tests of runtime OTS items: `test/OtsSoftwareTests/{OtsName}Tests.cs`
- SysML2 model: `docs/sysml2/model/ots.sysml` and `docs/sysml2/model/shared.sysml`

Review-sets: defined in `.reviewmark.yaml`

## References

- PrintMark User Guide — the compiled User Guide document for this repository.
- PrintMark Repository — the PrintMark source repository hosted on
  GitHub.
