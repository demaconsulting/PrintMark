# Introduction

This document provides the detailed design for PrintMark: a .NET library that compiles Markdown into print-ready,
tagged PDF documents, and the `printmark` command-line tool that runs it.

## Purpose

The purpose of this document is to serve as the design entry point and provide detailed design
specifications for the PrintMark system. This documentation enables formal code
review by providing implementation specifications, supports compliance auditing by maintaining
clear traceability from requirements through design to code, aids maintenance by documenting
system structure and interactions, and ensures quality assurance through detailed technical
specifications.

This document is intended for:

- Software developers implementing and maintaining the system
- Code reviewers validating implementation against design
- Compliance auditors tracing requirements through design to implementation
- Quality assurance teams validating system behavior

## Scope

This document covers the detailed design of the PrintMark system and its constituent
software items, specifically:

- **PrintMarkLibrary (System)** — The .NET library that compiles Markdown into print-ready, tagged PDF documents
- **Compiler (Unit)** — The public entry point, its options and result, and the public input and report types
- **MarkdownParser (Unit)** — Turns Markdown sources into the document model, with fallbacks and diagnostics
- **DocumentModel (Unit)** — The format-independent document description
- **Theming (Subsystem)** — Page geometry and appearance, with the **Theme** and **BuiltInTheme** units
- **Layout (Subsystem)** — Document and theme to pages of positioned content, with the **FontLibrary**,
  **LineBreaker**, **BlockLayouter**, **Paginator**, and **PageLayout** units
- **Rendering (Subsystem)** — Pages of positioned content to a tagged PDF file, with the **PdfRenderer** and
  **StructureTagger** units
- **PrintMarkTool (System)** — The `printmark` command-line tool that compiles Markdown files into one PDF file
- **Program (Unit)** — The entry point of the tool: help command, dispatch, and exit code
- **Cli (Subsystem)** — The command-line interface, with the **Context**, **HelpCommand**, **CompileCommand**, and
  **FileIdentity** units
- **SelfTest (Subsystem)** — The self-validation behind `--validate`, with the **Validation** unit
- **Utilities (Subsystem)** — Shared helpers, with the **PathHelpers** unit

The following runtime OTS items and the Shared Package are also covered. They are consumed by the library or the tool at
run time, but PrintMark delivers only some of them itself: the Liberation Fonts are shipped inside the library assembly
(with their license) and the help cards inside the tool assembly, while Markdig, HelpCards, TestResults, and PdfKit are
packages that NuGet restores as dependencies of the PrintMark packages and that PrintMark does not redistribute:

- **Markdig** — Markdown parser (a package dependency of the library)
- **Liberation Fonts** — bundled typefaces, shipped in the library assembly and embedded in the output
- **HelpCards** — built-in help of the tool, served from help cards embedded in the tool assembly (the HelpCards
  package renders them)
- **TestResults** — writes the self-validation results of the tool as TRX or JUnit XML (a package dependency of the
  tool)
- **PdfKit** (Shared Package) — PDF writing and font embedding (a package dependency consumed by the library)

The following OTS items are also covered. All of them are OTS tools that build, test, and
document the library and the tool but never ship with them:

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

Version applicability: This design applies to all versions of the PrintMark.

The following topics are explicitly excluded from this design documentation:

- External library internals and third-party OTS components
- Build pipeline configuration and CI/CD processes
- Deployment, packaging, and distribution mechanisms
- Infrastructure and hosting environment details
- Test projects and test infrastructure

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the
diagram below by SysML2Tools as part of the build pipeline. AI agents should query the
SysML2 model directly (see the `sysml2tools-query` skill) rather than parsing this
diagram or the prose below. The system captures the shipped runtime composition only;
the OTS tools listed in Scope never ship, so they are the parts of the `Toolchain` in
`docs/sysml2/model/tools.sysml`, drawn in *OTS Integration Design*.

![Software Structure](SoftwareStructureView.svg)

The structure view shows the two systems of the repository, PrintMarkLibrary and PrintMarkTool. PrintMarkLibrary
consists of three units directly under it (`Compiler`, `MarkdownParser`, and `DocumentModel`), the `Theming` subsystem
with its two units (`Theme` and `BuiltInTheme`), the `Layout` subsystem with its five units (`FontLibrary`,
`LineBreaker`, `BlockLayouter`, `Paginator`, and `PageLayout`), and the `Rendering` subsystem with its two units
(`PdfRenderer` and `StructureTagger`). Its runtime OTS items (Markdig and the Liberation Fonts) and its Shared Package
(PdfKit) are parts of the system in the model. PrintMarkTool consists of one unit directly under it (`Program`), the
`Cli` subsystem with its four units (`Context`, `HelpCommand`, `CompileCommand`, and `FileIdentity`), the `SelfTest`
subsystem with its unit `Validation`, and the `Utilities` subsystem with its unit `PathHelpers`; its runtime OTS items
are HelpCards and TestResults. The tool uses the library only through the public API of the `Compiler` unit.

The diagram below complements the structure view by showing the library in its run-time context: the `printmark` tool
or an application calls the public entry point of the library (`Compiler`), which runs the parser, the `Layout`
subsystem, and the `Rendering` subsystem in order, and the library relies on Markdig, the Liberation Fonts, and PdfKit.
The `Theming` subsystem supplies the page geometry and styles to the layout. The SysML2 model remains the authority
when the diagram and the model disagree.

![Architecture of PrintMark: the printmark tool or an application calls the Compiler of the library, which runs the
Markdown parser, the layout engine, and the PDF renderer, and returns a tagged PDF file, the page count, and
diagnostics](architecture.svg)

## Folder Layout

The source code folder structure mirrors the software structure organization, with file paths
and descriptions as follows:

```text
src/DemaConsulting.PrintMark/
├── PrintMarkCompiler.cs        — Public entry point of the library (Compiler unit)
├── CompileOptions.cs           — Public options of a compilation (Compiler unit)
├── CompileResult.cs            — Public result: diagnostics and page count (Compiler unit)
├── MarkdownSource.cs           — Public named Markdown input (Compiler unit)
├── PageSize.cs                 — Public paper size enumeration (Compiler unit)
├── Diagnostic.cs               — Public report type (Compiler unit)
├── DiagnosticSeverity.cs       — Public severity enumeration (Compiler unit)
├── DiagnosticCodes.cs          — Stable diagnostic code constants (Compiler unit)
├── DocumentModel.cs            — Document, block, and inline model types (DocumentModel unit)
├── MarkdownParser.cs           — Markdig tree to document model conversion (MarkdownParser unit)
├── NamespaceDoc.cs             — Namespace documentation that ApiMark turns into the API reference landing page
├── Theming/
│   ├── Theme.cs                — Typed page geometry and appearance values (Theme unit)
│   └── BuiltInTheme.cs         — Default theme per paper size (BuiltInTheme unit)
├── Layout/
│   ├── FontLibrary.cs         — Bundled font faces, measuring, and character substitution (FontLibrary unit)
│   ├── LineBreaker.cs         — Greedy line breaking, justification, and code wrapping (LineBreaker unit)
│   ├── BlockLayouter.cs       — Blocks to rows: lists, quotations, code, headings, spacing (BlockLayouter unit)
│   ├── FlowRow.cs             — Row types produced by the block layouter (BlockLayouter unit)
│   ├── Paginator.cs           — Rows to pages, header and footer, positions (Paginator unit)
│   ├── PageLayout.cs          — Positioned-box types and structure elements (PageLayout unit)
│   └── Fonts/thirdparty/       — Bundled Liberation Fonts, license texts, and provenance note (Liberation Fonts OTS item)
└── Rendering/
    ├── PdfRenderer.cs         — Pages to a tagged PDF file: drawing, links, metadata (PdfRenderer unit)
    └── StructureTagger.cs     — Structure elements of the tagged file in reading order (StructureTagger unit)
```

Folders mirror subsystems (`Theming/`, `Layout/`, `Rendering/`); units directly under the system sit at the top of the
project folder. The `Layout/Fonts/thirdparty/` folder is data of the Liberation Fonts OTS item, not a software unit.

```text
src/DemaConsulting.PrintMark.Tool/
├── Program.cs                  — Entry point of the tool: help command, dispatch, exit code (Program unit)
├── Cli/
│   ├── Context.cs              — Argument parsing, output channels, and exit code (Context unit)
│   ├── HelpCommand.cs          — The built-in `help` command (HelpCommand unit)
│   ├── CompileCommand.cs       — Compiles the Markdown files into one PDF file (CompileCommand unit)
│   └── FileIdentity.cs         — Decides whether two file names reach the same file (FileIdentity unit)
├── Help/                       — Help cards embedded in the assembly (data of the HelpCommand unit)
├── SelfTest/
│   └── Validation.cs           — The self-validation suite behind `--validate` (Validation unit)
└── Utilities/
    └── PathHelpers.cs          — Output folder creation (PathHelpers unit)
```

The tool follows the same rule: `Cli/`, `SelfTest/`, and `Utilities/` are subsystems, and `Program.cs` is the unit
directly under the system. The `Help/` folder holds the help cards, which are data of the `HelpCommand` unit.

## Document Conventions

Throughout this document:

- Class names, method names, property names, and file names appear in `monospace` font.
- The word **shall** denotes a design constraint that the implementation must satisfy.
- Section headings within each unit chapter follow a consistent structure: overview, data model,
  methods/algorithms, and interactions with other units.
- Text tables are used in preference to diagrams, which may not render in all PDF viewers.

## Companion Artifact Structure

Each software item has corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case; the systems are `print-mark-library` and
  `print-mark-tool`)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/{Project}/.../{Item}.cs` (PascalCase for C#; the projects are `DemaConsulting.PrintMark` and
  `DemaConsulting.PrintMark.Tool`)
- Tests: `test/{Project}.Tests/.../{Item}Tests.cs` (PascalCase for C#)
- SysML2 model: `docs/sysml2/model/{system}/.../{item}.sysml` (kebab-case)
- Review-sets: defined in `.reviewmark.yaml`

Runtime OTS items and Shared Packages have parallel artifacts that sit beside the system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml` and `docs/reqstream/shared/{package-name}.yaml`
- Design (integration and usage): `docs/design/ots/{ots-name}.md` and `docs/design/shared/{package-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md` and `docs/verification/shared/{package-name}.md`
- Tests of runtime OTS items: `test/OtsSoftwareTests/{OtsName}Tests.cs` (never prefixed with a system name) for
  Markdig, the Liberation Fonts, and TestResults; HelpCards is verified through the tests of the tool
  (`test/DemaConsulting.PrintMark.Tool.Tests/`). Shared Packages are verified by direct tests of the package in
  `test/OtsSoftwareTests/PdfKitTests.cs` and by tests of the system that uses them
- SysML2 model: `docs/sysml2/model/ots.sysml` and `docs/sysml2/model/shared.sysml`

## References

- [REF-1] CommonMark Specification, version 0.31.2 (<https://spec.commonmark.org/0.31.2/>)
- [REF-2] ISO 32000-2:2020, Document management — Portable document format — Part 2: PDF 2.0
- [REF-3] ISO 14289-1:2014, Document management applications — Electronic document file format enhancement for
  accessibility — Part 1: Use of ISO 32000-1 (PDF/UA-1)
- [REF-4] RFC 3986, Uniform Resource Identifier (URI): Generic Syntax, IETF, 2005
- [REF-5] RFC 6068, The mailto URI Scheme, IETF, 2010
- [REF-6] SOURCE_DATE_EPOCH specification, Reproducible Builds project
  (<https://reproducible-builds.org/specs/source-date-epoch/>)
