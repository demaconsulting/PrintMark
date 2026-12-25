# Introduction

This document provides the verification design for PrintMark, a .NET library that compiles Markdown into print-ready,
tagged PDF documents, and for the command-line tool `printmark` that compiles Markdown files with it.

## Purpose

The purpose of this document is to serve as the verification design entry point and document how requirements
are tested across all software items in the PrintMark system. This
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
- **PandocPreprocessor (Unit)** — Rewrites Pandoc list markers into ordinary ones of the same width, records the
  list styles, and cuts Pandoc tables into cells behind a placeholder
- **DocumentModel (Unit)** — The format-independent document description
- **CodeHighlighter (Unit)** — The dependency-free token scanner for C#, PowerShell, JSON, YAML, XML, shell, TOML, INI,
  Markdown, Python, JavaScript, TypeScript, SQL, Dockerfile, diff, Groovy, and nginx code
- **PrintMarkHelp (Unit)** — The help cards of the library, with their closed tag vocabulary, for hosts and AI tools
- **Project (Subsystem)** — The project file, the Pandoc import, and the document metadata, with the **YamlReader**,
  **ProjectFile**, **ProjectLoader**, **PandocImport**, and **DocumentMetadata** units
- **Navigation (Subsystem)** — Heading anchors and cross-file link targets, with the **AnchorSlug** and **LinkTargets**
  units
- **Theming (Subsystem)** — YAML themes, their layering, page templates, and field substitution, with the **Theme**,
  **BuiltInTheme**, **ThemeLayers**, **ThemeBinder**, **PageTemplate**, and **FieldTemplate** units
- **Layout (Subsystem)** — Document and theme to pages of positioned content, with the **FontLibrary**,
  **LineBreaker**, **BlockLayouter**, **TableLayouter**, **ImageLibrary**, **MathRenderer**, **SvgTranslator**,
  **SignatoryModel**,
  **Paginator**, **PageNumbering**, **PageLayerPainter**, **BoxMath**, and **PageLayout** units
- **Rendering (Subsystem)** — Pages of positioned content to a tagged PDF file, with the **PdfRenderer**,
  **VectorPainter**, and **StructureTagger** units
- **PrintMarkTool (System)** — The command-line tool `printmark` that compiles Markdown files or a project into a PDF
  file with the library
- **Program (Unit)** — The entry point of the tool: error handling, dispatch, version, and usage output
- **Cli (Subsystem)** — Command-line parsing and the commands, with the **Context**, **HelpCommand**, and
  **CompileCommand** units
- **SelfTest (Subsystem)** — Self-validation of the tool, with the **Validation** unit

The following runtime OTS items and Shared Packages are also covered. The library or the tool consumes them at run time;
PrintMark does not redistribute them, except that the help cards are shipped inside the library and tool assemblies.
NuGet restores the other items as dependencies of the PrintMark packages (the tool package bundles the library and its
dependencies and ships the license files of the font packages):

- **Markdig** — Markdown parser (library)
- **YamlDotNet** — YAML parser (library)
- **PdfKit** (Shared Package) — PDF writing, font embedding, vector content, navigation, attachments, PDF/A-3, and
  signature fields
  (library)
- **Fonts** (Shared Package) — the Liberation, Noto, and Montserrat font files with their license texts, the resolution
  of font
  families, and the fallback from one face to another for each character (library)
- **FileScope** (Shared Package) — file and path access with a caller-chosen link policy (library and tool)
- **CanvasNet** (Shared Package) — drawing of SVG pictures and diagrams, and SVG output of diagrams (library)
- **HelpCards** — built-in help library (library and tool)
- **TestResults** — test-results serialization library (tool)

The following OTS items are also covered. All of them are OTS tools that build, test, and
document the library but never ship with it:

- **ApiMark** — Markdown API reference generation tool
- **BuildMark** — build-notes documentation tool
- **CanvasNet tool** — authoring-time diagram and picture renderer, and CI self-validation
- **FileAssert** — document assertion tool
- **LintMark** — Markdown lint and auto-fix tool
- **ReqStream** — requirements traceability tool
- **ReviewMark** — file review enforcement tool
- **SarifMark** — SARIF report conversion tool
- **SbomMark** — package SBOM generation and checking tool
- **SonarMark** — SonarCloud quality report tool
- **SonarScanner** — SonarCloud analysis submission tool
- **SysML2Tools** — architecture model lint and diagram rendering tool
- **TextLint** — spell-checking tool
- **veraPDF** — PDF/A and PDF/UA validation tool
- **VersionMark** — tool-version documentation tool
- **xUnit** — unit-testing framework
- **YamlLint** — YAML lint and auto-fix tool

This verification documentation covers the same software items as the design documentation.

## System-Level Test Strategy

The two systems are verified at three levels. **Unit tests** exercise one unit in isolation (for example the YAML
reader, the page numbering, or the table layouter) and are named after the unit. **Subsystem tests** exercise the units
of a subsystem together through the entry point of the subsystem (for example `Paginator` for Layout). **System tests**
exercise only the public interface: the library tests compile documents through `PrintMarkCompiler` the way a consumer
does and read the PDF file back with PdfKit (page counts and boxes, text, tagged structure, links, outlines, named
destinations, page labels, embedded files, fonts, and the PDF/UA and PDF/A checkers); the tool tests run the published
tool as a process and check its exit code, its output channels, and the files that it writes.

The major features that arrived with projects and themes are verified at system level as follows:

- **Projects, Pandoc import, metadata layers**: Compile a native project and a Pandoc defaults file end to end; options
  win over the project, the project over the front matter
- **Themes and page templates**: Compile with theme files layered over the built-in theme; read back the furniture, the
  media boxes, and the labels of the pages
- **Page numbering and part starts**: Read back the page labels and the blank pages that a part rule inserts
- **Tables, figures, diagrams, code, admonitions**: Compile Markdown that uses each construct and read back the tagged
  structure (table cells, figures with alternative text, code, notes)
- **Vector pictures**: Compile diagrams and SVG pictures and read back the page content (paths and text, no image
  object), the figure structure, the PDF/A and accessibility findings, the same bytes for the same input, and, for every
  fallback to pixels, the information that names the reason
- **Contents, bookmarks, cross-file links**: Read back the contents entries with page numbers, the outline, the named
  destinations, and the link annotations; strict mode turns a missing target into an error
- **Signatories, revisions, signature fields**: Read back the generated tables and signature lines; the empty signature
  fields are on the lines when enabled
- **PDF/A-3 and attachments**: Compile with a PDF/A level and read back the identification, the embedded files, and the
  checker findings
- **Tool options (`--project`, `--theme`, `--meta`, `--pdfa`, `--attach-sources`, `--strict`)**: Run the tool process
  and read back the file that it writes and the exit code

The documents of the repository are compiled by the tool in the build pipeline and asserted by FileAssert; that is the
repository-level evidence of the tool on real documents.

Version applicability: This verification design applies to all versions of the PrintMark.

The following topics are explicitly excluded from this verification documentation:

- Build pipeline and CI/CD process testing
- Infrastructure and hosting environment testing
- Test projects and test infrastructure (they provide the verification evidence and are not themselves software items
  under verification)

## Companion Artifact Structure

Each software item covered by this document has corresponding artifacts in parallel directory
trees. The two systems sit at the root of each tree as files named after the system, and subsystems and units sit in
nested folders. The system artifacts are:

- Requirements: `docs/reqstream/{system}.yaml` (kebab-case)
- Design docs: `docs/design/{system}.md` (kebab-case)
- Verification design: `docs/verification/{system}.md` (kebab-case)
- Tests: `test/{System}.Tests/` (the file names are not tied to the system name)

The subsystem and unit artifacts are nested; `{item}` is the kebab-case name of a subsystem or a unit, and the path
between `{system}/` and `{item}` holds the names of its parent subsystems (a unit directly under a system has none):

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/{System}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/{System}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

Here `{System}` is `DemaConsulting.PrintMark` for the library and `DemaConsulting.PrintMark.Tool` for the tool, and
`{system}` in the other paths is `print-mark-library` or `print-mark-tool`.

OTS tools have parallel artifacts in:

- Requirements: `docs/reqstream/ots/tools/{tool-name}.yaml` (kebab-case)
- Verification: `docs/verification/ots/tools/{tool-name}.md` (kebab-case)
- SysML2 model: `docs/sysml2/model/tools.sysml` (one `part` of the `Toolchain` per tool)

Runtime OTS items and Shared Packages have parallel artifacts in:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml` and `docs/reqstream/shared/{package-name}.yaml` (kebab-case)
- Verification: `docs/verification/ots/{ots-name}.md` and `docs/verification/shared/{package-name}.md` (kebab-case)
- Tests of runtime OTS items (Markdig, YamlDotNet, TestResults, HelpCards) and of the PdfKit, Fonts,
  FileScope, and CanvasNet shared packages: `test/OtsSoftwareTests/{OtsName}Tests.cs`
- SysML2 model: `docs/sysml2/model/ots.sysml` and `docs/sysml2/model/shared.sysml`

Review-sets: defined in `.reviewmark.yaml`

## References

- [REF-1] CommonMark Specification, version 0.31.2 (<https://spec.commonmark.org/0.31.2/>)
- [REF-2] ISO 32000-2:2020, Document management — Portable document format — Part 2: PDF 2.0
- [REF-3] ISO 14289-1:2014, Document management applications — Electronic document file format enhancement for
  accessibility — Part 1: Use of ISO 32000-1 (PDF/UA-1)
- [REF-4] RFC 3986, Uniform Resource Identifier (URI): Generic Syntax, IETF, 2005
- [REF-5] RFC 6068, The mailto URI Scheme, IETF, 2010
- [REF-6] SOURCE_DATE_EPOCH specification, Reproducible Builds project
  (<https://reproducible-builds.org/specs/source-date-epoch/>)
