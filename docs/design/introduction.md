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
- **PandocPreprocessor (Unit)** — Rewrites Pandoc list markers (`(a)`, `iv.`, `#.`) into ordinary ones of the same width
  and records the list styles, and stands in a placeholder for Pandoc tables, before the parser reads a source
- **DocumentModel (Unit)** — The format-independent document description
- **CodeHighlighter (Unit)** — The dependency-free token scanner for C#, PowerShell, JSON, YAML, XML, shell, TOML, INI,
  Markdown, Python, JavaScript, TypeScript, SQL, Dockerfile, diff, Groovy, nginx, C, C++, and VHDL code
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
- **PrintMarkTool (System)** — The `printmark` command-line tool that compiles Markdown files or a project into one
  PDF file
- **Program (Unit)** — The entry point of the tool: help command, dispatch, and exit code
- **Cli (Subsystem)** — The command-line interface, with the **Context**, **HelpCommand**, and **CompileCommand** units
- **SelfTest (Subsystem)** — The self-validation behind `--validate`, with the **Validation** unit

The following runtime OTS items and Shared Packages are also covered. They are consumed by the library or the tool at
run time, but PrintMark delivers only some of them itself: the help cards are shipped inside the library and tool
assemblies, while Markdig, SharpYaml, HelpCards, TestResults, PdfKit, Fonts, FileScope, and CanvasNet are packages that
NuGet restores as dependencies of the PrintMark packages and that PrintMark does not redistribute (the tool package
bundles the library and its dependencies and ships the license files of the font packages):

- **Markdig** — Markdown parser (a package dependency of the library)
- **SharpYaml** — YAML library whose model of nodes the project reader turns into a small tree (a package dependency
  of the library)
- **HelpCards** — built-in help of the library and of the tool, served from help cards embedded in their assemblies (the
  HelpCards package loads, validates, and renders them)
- **TestResults** — writes the self-validation results of the tool as TRX or JUnit XML (a package dependency of the
  tool)
- **PdfKit** (Shared Package) — PDF writing, font embedding, navigation, attachments, PDF/A-3, and empty signature
  fields (the `PdfKit.Core` and `PdfKit.Signing` packages, consumed by the library)
- **Fonts** (Shared Package) — the Liberation, Noto, and Montserrat font files with their license texts, the resolution
  of font families, and the fallback from one face to another for each character (the `DemaConsulting.Fonts` package
  and its six data packages, consumed by the library)
- **FileScope** (Shared Package) — safe, consistent file and path access with a caller-chosen link mode (a package
  dependency consumed by the library and the tool)
- **CanvasNet** (Shared Package) — draws SVG pictures and diagram sources, and writes the SVG of diagrams (the
  `CanvasNet.Viewer` package, consumed by the library)

The following OTS items are also covered. All of them are OTS tools that build, test, and
document the library and the tool but never ship with them:

- **ApiMark** — Markdown API reference generation tool
- **BuildMark** — build-notes documentation tool
- **CanvasNet tool** — authoring-time diagram and picture renderer, user guide figure builder, and CI self-validation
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

The documents of the repository are built by PrintMark itself, so the repository has no HTML or Pandoc tool chain.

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
consists of six units directly under it (`Compiler`, `MarkdownParser`, `PandocPreprocessor`, `DocumentModel`,
`CodeHighlighter`, and `PrintMarkHelp`), the
`Project` subsystem with its five units (`YamlReader`, `ProjectFile`, `ProjectLoader`, `PandocImport`, and
`DocumentMetadata`), the `Navigation` subsystem with its two units (`AnchorSlug` and `LinkTargets`), the `Theming`
subsystem with its six units (`Theme`, `BuiltInTheme`, `ThemeLayers`, `ThemeBinder`, `PageTemplate`, and
`FieldTemplate`), the `Layout` subsystem with its thirteen units (`FontLibrary`, `LineBreaker`, `BlockLayouter`,
`TableLayouter`, `ImageLibrary`, `MathRenderer`, `SvgTranslator`, `SignatoryModel`, `Paginator`, `PageNumbering`,
`PageLayerPainter`,
`BoxMath`, and `PageLayout`), and the `Rendering` subsystem with its three units (`PdfRenderer`, `VectorPainter`, and
`StructureTagger`). Its runtime OTS
items (Markdig, SharpYaml, and HelpCards) and its Shared Packages (PdfKit, Fonts, FileScope, and
CanvasNet) are
parts of the system in the model. PrintMarkTool consists of one unit directly under it (`Program`), the `Cli` subsystem
with its three units (`Context`, `HelpCommand`, and `CompileCommand`), and the `SelfTest` subsystem with its unit
`Validation`; its runtime OTS items are HelpCards and TestResults, and its Shared Package is FileScope. The tool uses
the library only through its public API: the `Compiler` unit and the help of the `PrintMarkHelp` unit.

A unit is a class or a tightly coupled set of types that is specified, tested, and reviewed as one, and it has its own
requirements, design, verification design, and review set. Helper types that no requirement specifies apart from their
unit are parts of that unit: `LabelRegistry` and the other types of `Layout/CrossReferences.cs` are parts of
`BlockLayouter`, `ThemeAssets` is a part of `ThemeLayers`, and the style sheet code of `SvgTranslator.Styles.cs` is a
partial file of `SvgTranslator`. Each of those design documents states this in its *Unit boundary* paragraph.
`MathRenderer`, which has requirements, a design, a verification design, and a review set of its own and is called
through a narrow contract, is a unit.

The diagram below complements the structure view by showing the library in its run-time context: the `printmark` tool or
an application calls the public entry point of the library (`Compiler`) with Markdown files, a project file or Pandoc
defaults, theme files, and options. The `Compiler` runs four stages in order: the `Project` subsystem loads the document
(the project file, the layered metadata, the parts, and the attachments), the `MarkdownParser` turns the Markdown into
the `DocumentModel`, the `Layout` subsystem turns the model into pages, and the `Rendering` subsystem writes the tagged
PDF file, with PDF/A-3 identification and attachments when asked for, and reports the diagnostics. The `Theming`
subsystem supplies the page templates and styles to the layout, and the `Navigation` subsystem supplies the anchors and
link targets that the parser, the layout, and the renderer use. The library relies on Markdig, SharpYaml, PdfKit, the
Fonts packages, FileScope, and CanvasNet (every file that it reads or writes goes through the scope or the content
resolver of the caller: a file scope, files held in memory, or a resolver of the caller's own; the library has no file
access of its own, a diagram is drawn in memory, and a compilation from files in memory creates no file at all). The
SysML2 model remains the authority when the diagram and the model disagree.

![Architecture of PrintMark: the printmark tool or an application calls the Compiler of the library, which takes
Markdown files, a project file, theme files, and options and runs the Project, MarkdownParser, Layout, and Rendering
stages in order, supported by Navigation and Theming, to produce a tagged PDF file, optional PDF/A-3 identification and
attachments, the page count, and diagnostics; Markdig, SharpYaml, PdfKit, the Fonts packages, FileScope, and
CanvasNet are the runtime dependencies](architecture.svg)

## Folder Layout

The source code folder structure mirrors the software structure organization, with file paths
and descriptions as follows:

```text
src/DemaConsulting.PrintMark/
├── PrintMarkCompiler.cs        — Public entry point of the library (Compiler unit)
├── CompileOptions.cs           — Public options of a compilation (Compiler unit)
├── CompileResult.cs            — Public result: diagnostics and page count (Compiler unit)
├── MarkdownSource.cs           — Public named Markdown input (Compiler unit)
├── SourceContent.cs            — The listing or figure that a code, text, or picture file contributes (Compiler unit)
├── ThemeSource.cs              — Public named theme given as text, a stream, or a file (Compiler unit)
├── AttachmentSource.cs         — Public file held in memory, embedded as a PDF/A-3 associated file (Compiler unit)
├── AttachmentRelationship.cs   — Public relationship of an attached file to the document (Compiler unit)
├── FontSource.cs               — Public font held in memory, offered as a fallback font for other scripts (Compiler unit)
├── PageSize.cs                 — Public paper size enumeration (Compiler unit)
├── PdfALevel.cs                — Public PDF/A conformance level enumeration (Compiler unit)
├── PrintMarkProject.cs         — Public loaded project that the compiler compiles (Compiler unit)
├── ProjectOverrides.cs         — Public command-line overrides of a project (Compiler unit)
├── FileReadLog.cs              — Public set of the files that a load and a compilation read, by file identity (Compiler
│                                 unit)
├── GeneratedParts.cs           — Generated revision-history and signatory parts (Compiler unit)
├── Diagnostic.cs               — Public report type (Compiler unit)
├── DiagnosticSeverity.cs       — Public severity enumeration (Compiler unit)
├── DiagnosticCodes.cs          — Public stable diagnostic code constants, never renumbered or reused (Compiler unit)
├── DiagnosticInfo.cs           — Public description of one diagnostic code (Compiler unit)
├── DiagnosticCatalog.cs        — Public immutable list of every diagnostic code with its description (Compiler unit)
├── SeverityPolicy.cs           — Internal final pass that applies per-code severity overrides (Compiler unit)
├── TextDecoder.cs              — The one decoder of every text input: UTF-8, UTF-16/32 with a mark, PM0055/PM0056 (Compiler unit)
├── CompilePhase.cs             — Public phases of a compilation that a progress report names (Compiler unit)
├── CompileProgress.cs          — Public progress report: phase, part, and page (Compiler unit)
├── CompileControl.cs           — Internal token and progress sink of one compilation (Compiler unit)
├── DocumentModel.cs            — Document, block, and inline model types (DocumentModel unit)
├── MarkdownParser.cs           — Markdig tree to document model conversion (MarkdownParser unit)
├── MarkdownParser.Pandoc.cs    — Pandoc constructs of the conversion: list styles, heading and span attributes, page
│                                 breaks, line blocks (MarkdownParser unit)
├── MarkdownParser.Include.cs   — The listing of a fenced code block with `include=` (MarkdownParser unit)
├── IncludeReader.cs            — Reads the file of an include through the content resolver (MarkdownParser unit)
├── LineSpec.cs                 — Reads and applies the line ranges of a listing (DocumentModel unit)
├── TexMathSyntax.cs            — The rules and the inline parser of TeX math between dollar signs (MarkdownParser unit)
├── PandocPreprocessor.cs       — Rewriting of Pandoc list markers before parsing (PandocPreprocessor unit)
├── PandocPreprocessor.Tables.cs — Pandoc simple, headerless, and multiline tables (PandocPreprocessor unit)
├── MetaValue.cs                — Metadata value types (DocumentMetadata unit)
├── NamespaceDoc.cs             — Namespace documentation that ApiMark turns into the API reference landing page
├── Help/
│   ├── PrintMarkHelp.cs        — The help source, the catalog, and the tokens (PrintMarkHelp unit)
│   ├── HelpTags.cs             — The closed vocabulary of the tags of the cards (PrintMarkHelp unit)
│   ├── NamespaceDoc.cs         — Namespace documentation of the help namespace (PrintMarkHelp unit)
│   └── Cards/                  — The help cards of the library: `_source.md` and one Markdown file for each card
│                                 (PrintMarkHelp unit)
├── Highlighting/
│   ├── CodeHighlighter.cs      — Entry point: language lookup and token scanning, code tokens (CodeHighlighter unit)
│   ├── CodeToken.cs            — Token kinds, which decide the color (CodeHighlighter unit)
│   ├── ConfigScanner.cs        — INI and TOML scanner (CodeHighlighter unit)
│   ├── DiffScanner.cs          — Unified diff scanner (CodeHighlighter unit)
│   ├── GenericScanner.cs       — Scanner for C-like, PowerShell-like, scripting code, and JSON (CodeHighlighter unit)
│   ├── GenericScanner.Dialects.cs — Dialect rules of shell, Python, Dockerfile, nginx (CodeHighlighter unit)
│   ├── Languages.cs            — Language definitions and keyword tables (CodeHighlighter unit)
│   ├── Languages.Scripting.cs  — Definitions of the scripting languages (CodeHighlighter unit)
│   ├── Languages.Systems.cs    — Definitions of C, C++, and VHDL (CodeHighlighter unit)
│   ├── MarkdownScanner.cs      — Markdown scanner (CodeHighlighter unit)
│   ├── XmlScanner.cs           — XML scanner (CodeHighlighter unit)
│   └── YamlScanner.cs          — YAML scanner (CodeHighlighter unit)
├── Project/
│   ├── YamlReader.cs           — YAML events to a node tree with positions (YamlReader unit)
│   ├── YamlNode.cs             — Immutable YAML node tree (YamlReader unit)
│   ├── YamlBinder.cs           — Typed access to YAML nodes (YamlReader unit)
│   ├── ProjectFile.cs          — Project, part, run, and output specifications (ProjectFile unit)
│   ├── DocumentSpec.cs         — Kinds and specifications of the parts of a document (ProjectFile unit)
│   ├── AttachmentFile.cs       — Files to embed in the output (ProjectFile unit)
│   ├── FileEntry.cs            — Types of file, the extension map, and the entry of a file list (ProjectFile unit)
│   ├── FileEntryReader.cs      — The map form of an entry of a file list (ProjectFile unit)
│   ├── ProjectLoader.cs        — Loading, validating, and overriding a project (ProjectLoader unit)
│   ├── PandocImport.cs         — Pandoc defaults and title files to a project (PandocImport unit)
│   ├── DocumentMetadata.cs     — Metadata map, precedence, and PDF information (DocumentMetadata unit)
│   └── DocumentProperties.cs   — Custom properties: the block, the host facts, and their rules (DocumentMetadata unit)
├── Navigation/
│   ├── AnchorSlug.cs           — GitHub-compatible heading anchors (AnchorSlug unit)
│   └── LinkTargets.cs          — Link targets between files, strict mode (LinkTargets unit)
├── Theming/
│   ├── Theme.cs                — Typed theme model (Theme unit)
│   ├── FontWeight.cs           — Font weight keywords, strong and class rules, font file keys (Theme unit)
│   ├── Length.cs               — Length values and units (Theme unit)
│   ├── TableStyle.cs           — Table style values (Theme unit)
│   ├── FigureStyle.cs          — Figure style values (Theme unit)
│   ├── NavigationStyle.cs      — Outline (bookmark) and navigation style values (Theme unit)
│   ├── SignatoryStyle.cs       — Signatory block style values (Theme unit)
│   ├── BuiltInTheme.cs         — Default theme per paper size (BuiltInTheme unit)
│   ├── BuiltInThemeYaml.cs     — The built-in theme as YAML text (BuiltInTheme unit)
│   ├── ThemeLayers.cs          — Layered loading of built-in, project, and override themes (ThemeLayers unit)
│   ├── ThemeAssets.cs          — Resolver of the fonts and images of host themes, by the folder of each theme (ThemeLayers unit)
│   ├── ThemeBinder.cs          — YAML nodes to theme values with diagnostics (ThemeBinder unit)
│   ├── FaceOrigins.cs          — Where in a theme file a style asks for a face, for PM0052 (ThemeBinder unit)
│   ├── ThemeKeys.cs            — The keys that a theme file accepts, by place (ThemeBinder unit)
│   ├── PageTemplate.cs         — Page masters, slots, rules, layers, and labels (PageTemplate unit)
│   └── FieldTemplate.cs        — Field substitution in header and footer text (FieldTemplate unit)
├── Layout/
│   ├── FontLibrary.cs          — Font faces, fallback faces, measuring, and character replacement (FontLibrary unit)
│   ├── CustomFonts.cs          — Fonts that a theme names (FontLibrary unit)
│   ├── SystemFonts.cs          — Installed fonts as the opt-in last resort, and the scripts they cover (FontLibrary unit)
│   ├── LineBreaker.cs          — Greedy line breaking, justification, and code wrapping (LineBreaker unit)
│   ├── BlockLayouter.cs        — Blocks to rows: lists, quotations, headings, spacing (BlockLayouter unit)
│   ├── BlockLayouter.Code.cs   — Code blocks and admonitions (BlockLayouter unit)
│   ├── BlockLayouter.Figures.cs      — Figures and captions (BlockLayouter unit)
│   ├── BlockLayouter.InlineImages.cs — Pictures inside the text of a paragraph (BlockLayouter unit)
│   ├── BlockLayouter.Math.cs         — TeX math: equations in every place of text, display equations and numbers (BlockLayouter unit)
│   ├── BlockLayouter.ListMarkers.cs  — Markers of numbered lists: digits, letters, roman numerals (BlockLayouter unit)
│   ├── BlockLayouter.PageBreaks.cs   — Page breaks written in the text (BlockLayouter unit)
│   ├── BlockLayouter.Signatories.cs  — Signatory blocks (BlockLayouter unit)
│   ├── BlockLayouter.Tables.cs — Tables (BlockLayouter unit)
│   ├── BlockLayouter.Toc.cs    — Table of contents and lists of figures and tables (BlockLayouter unit)
│   ├── FlowRow.cs              — Row types produced by the block layouter (BlockLayouter unit)
│   ├── TableLayouter.cs        — Column widths of tables (TableLayouter unit)
│   ├── ImageLibrary.cs         — Pictures: rasters, SVG, and diagrams as vector drawings or pixels (ImageLibrary unit)
│   ├── PictureRenderer.cs      — The one call of CanvasNet: SVG text and pixels in memory through a resolver (ImageLibrary unit)
│   ├── PictureOptions.cs       — The scale, size, and background of a picture, and the placement of an SVG drawing (ImageLibrary unit)
│   ├── SvgTranslator.cs        — SVG to a vector drawing, or the reason it cannot (SvgTranslator unit)
│   ├── MathRenderer.cs         — TeX math drawn by CanvasNet as a vector drawing with its baseline (MathRenderer unit)
│   ├── SvgTranslator.Values.cs, .Paths.cs, .Text.cs, .Markers.cs, .Filters.cs, .Raster.cs — Parts of the translator (SvgTranslator unit)
│   ├── VectorDrawing.cs        — Paths, text, and clips of a vector drawing, with no PDF type (SvgTranslator unit)
│   ├── SignatoryModel.cs       — Signers, groups, and signature fields (SignatoryModel unit)
│   ├── Paginator.cs            — Rows to pages, header and footer, positions (Paginator unit)
│   ├── PageNumbering.cs        — Page runs and labels (PageNumbering unit)
│   ├── PageLayerPainter.cs     — Layers of a page template (PageLayerPainter unit)
│   ├── LayerPainters.cs        — Values and painters of the layers of one page (PageLayerPainter unit)
│   ├── BoxMath.cs              — Box placement and image fitting arithmetic of layers (BoxMath unit)
│   └── PageLayout.cs           — Positioned-box types and structure elements (PageLayout unit)
└── Rendering/
    ├── PdfRenderer.cs          — Pages to a tagged PDF file: drawing, links, metadata, attachments (PdfRenderer unit)
    ├── VectorPainter.cs        — Vector drawings of figures as PDF paths and real text (VectorPainter unit)
    └── StructureTagger.cs      — Structure elements of the tagged file in reading order (StructureTagger unit)
```

Folders mirror subsystems (`Project/`, `Navigation/`, `Theming/`, `Layout/`, `Rendering/`); units directly under the
system sit at the top of the project folder, except the `CodeHighlighter` unit, whose files are in `Highlighting/`, and
the `PrintMarkHelp` unit, whose code is in `Help/` and whose cards are in `Help/Cards/` (the cards sit one level deeper
because the folder also holds C#, and the project property `HelpCardsDirectory` names it). The library holds no font
file: the fonts come from the Fonts Shared Package. The documents of the
repository itself are described by project files (`docs/*/printmark.yaml`) that the `printmark` tool compiles, with the
theme `docs/theme/dema.theme.yaml`. That theme is the DEMA Consulting house theme: a single self-contained file that is
meant to be copied as it is into the other DEMA repositories, with no repository-specific text, so it is not a part of
PrintMark and no requirement covers it; its header comment lists the metadata fields it reads and how to override it.

```text
src/DemaConsulting.PrintMark.Tool/
├── Program.cs                  — Entry point of the tool: help command, dispatch, exit code (Program unit)
├── Cli/
│   ├── Context.cs              — Argument parsing, output channels, the read set, and exit code (Context unit)
│   ├── StagedOutput.cs         — An output written to a temporary file beside its target and committed at the end
│   │                             (Context unit)
│   ├── HelpCommand.cs          — The built-in `help` command (HelpCommand unit)
│   └── CompileCommand.cs       — Compiles the Markdown files into one PDF file (CompileCommand unit)
├── Help/                       — Help cards embedded in the assembly: the overlays of library cards and the topics of
│                                 the tool (data of the HelpCommand unit)
└── SelfTest/
    └── Validation.cs           — The self-validation suite behind `--validate` (Validation unit)
```

The tool follows the same rule: `Cli/` and `SelfTest/` are subsystems, and `Program.cs` is the unit
directly under the system. The `Help/` folder holds the help cards, which are data of the `HelpCommand` unit; the cards
about the files that a user writes are in the library (`PrintMarkHelp`), and the folder of the tool holds only overlays
that add the command line to them and the topics about the tool itself.

The folder `docs/user_guide/figures/` holds the sources of the pictures of the user guide: a manifest (`figures.psd1`),
a script (`build-figures.ps1`), small example projects (`tutorial/` and `gallery/`), and SVG composites (`compose/`).
The pictures themselves are generated and are not committed; the script is described in *CanvasNet* in the OTS design.
The schematics of the page anatomy (`docs/images/page-anatomy.svg` and `docs/images/layers-anatomy.svg`) are plain SVG
sources that PrintMark draws itself.

## Document Conventions

Throughout this document:

- Class names, method names, property names, and file names appear in `monospace` font.
- The word **shall** denotes a design constraint that the implementation must satisfy.
- Section headings within each unit chapter follow a consistent structure: overview, data model,
  methods/algorithms, and interactions with other units.
- Text tables are used in preference to diagrams, which may not render in all PDF viewers.

## Companion Artifact Structure

Each software item has corresponding artifacts in parallel directory trees. The two systems sit at the root of each
tree as files named after the system (kebab-case); subsystems and units sit in folders named after their system and
subsystem:

- System requirements: `docs/reqstream/{system}.yaml` (the systems are `print-mark-library` and `print-mark-tool`)
- System design: `docs/design/{system}.md`
- System verification design: `docs/verification/{system}.md`
- System SysML2 model: `docs/sysml2/model/{system}.sysml`
- System tests: `test/{Project}.Tests/` (the projects are `DemaConsulting.PrintMark` and
  `DemaConsulting.PrintMark.Tool`; the file names are not tied to the system name)

Subsystems and units follow nested patterns, in which `{item}` is the kebab-case name of a subsystem or a unit and the
path between `{system}/` and `{item}` holds the names of its parent subsystems (a unit directly under a system has
none):

- Requirements: `docs/reqstream/{system}/.../{item}.yaml`
- Design docs: `docs/design/{system}/.../{item}.md`
- Verification design: `docs/verification/{system}/.../{item}.md`
- Source code: `src/{Project}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/{Project}.Tests/.../{Item}Tests.cs` (PascalCase for C#)
- SysML2 model: `docs/sysml2/model/{system}/.../{item}.sysml` (kebab-case)
- Review-sets: defined in `.reviewmark.yaml`

Runtime OTS items and Shared Packages have parallel artifacts that sit beside the system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml` and `docs/reqstream/shared/{package-name}.yaml`
- Design (integration and usage): `docs/design/ots/{ots-name}.md` and `docs/design/shared/{package-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md` and `docs/verification/shared/{package-name}.md`
- Tests of runtime OTS items: `test/OtsSoftwareTests/{OtsName}Tests.cs` (never prefixed with a system name) for
  Markdig, SharpYaml, TestResults, and HelpCards. Shared Packages are verified by direct tests of
  the package in `test/OtsSoftwareTests/PdfKitTests.cs`, `test/OtsSoftwareTests/FontsTests.cs`,
  `test/OtsSoftwareTests/FileScopeTests.cs`, and
  `test/OtsSoftwareTests/CanvasNetTests.cs` and by tests of the system that uses them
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
