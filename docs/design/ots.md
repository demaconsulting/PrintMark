# OTS Integration Design

This document describes the overall Off-The-Shelf (OTS) integration strategy for the PrintMark repository.

## Overview

OTS items fall into two categories:

- **Runtime OTS items** are consumed by a package at run time. PrintMark ships the Liberation Fonts (inside the library
  assembly, with their license) and the help cards (inside the library and tool assemblies) itself; it does not
  redistribute the other items, which NuGet restores as dependencies of the PrintMark packages. PrintMarkLibrary has
  four: **Markdig**, the Markdown parser used by the `MarkdownParser` unit, **YamlDotNet**, the YAML parser used by the
  `YamlReader` unit, **HelpCards**, which loads and serves the help cards of the `PrintMarkHelp` unit, and **Liberation
  Fonts**, the bundled typefaces named by the default theme and embedded in the output. Each has an
  individual design document (`docs/design/ots/{ots-name}.md`) and is verified by a test file in
  `test/OtsSoftwareTests/`. PrintMarkTool has two: **HelpCards**, which serves the
  built-in `help` command from the help cards of the library and of the tool, and **TestResults**, which writes the
  self-validation results. They are verified by their own
  test files in `test/OtsSoftwareTests/` and by the tests of the tool itself. The package references for analyzers,
  SourceLink, SBOM generation, and ApiMark are private build-time assets that do not flow to consumers.
- **OTS tools** build, test, document, and check the library and the tool but never ship. Each one provides a
  stage of the documentation, requirements-traceability, testing, linting, and quality-reporting
  pipeline invoked by `build.ps1`, `lint.ps1`, `fix.ps1`, and the `.github/workflows/build.yaml` CI
  workflow. They are the parts of the `Toolchain` in `docs/sysml2/model/tools.sysml`:

![OTS Tools](ToolchainView.svg)

## Runtime OTS Items

| OTS Item | Purpose |
| --- | --- |
| Markdig | Parses Markdown source text into a typed syntax tree (see *markdig.md*) |
| YamlDotNet | Parses YAML text into events for the project reader (see *yaml-dot-net.md*) |
| Liberation Fonts | Bundled typefaces for the default appearance, embedded in the output (see *liberation-fonts.md*) |
| HelpCards | Serves the help cards of the library and the built-in `help` command of the tool (see *help-cards.md*) |
| TestResults | Writes the self-validation results of the tool as TRX or JUnit XML (see *test-results.md*) |

## OTS Tools

| OTS Tool | Purpose |
| --- | --- |
| ApiMark | Generates the Markdown API reference packed into the NuGet package |
| BuildMark | Generates build-notes documentation from GitHub Actions metadata |
| CanvasNet | Draws the diagrams and pictures of the documentation at authoring time; its self-validation runs in CI |
| FileAssert | Validates the generated PDF documents against acceptance criteria |
| LintMark | Lints and auto-fixes Markdown files |
| ReqStream | Enforces requirements-to-test traceability |
| ReviewMark | Enforces file review coverage and currency |
| SarifMark | Converts CodeQL SARIF results into a markdown report |
| SonarMark | Generates a SonarCloud quality report |
| SonarScanner | Submits the static analysis and coverage of the build to SonarCloud |
| SysML2Tools | Validates the SysML2 architecture model and renders its views to SVG |
| TextLint | Spell-checks documentation, configuration, and source files |
| veraPDF | Validates the PDF/A-3 and PDF/UA-1 output against the standards in CI |
| VersionMark | Captures and publishes tool-version information |
| xUnit | Discovers and executes unit and integration tests |
| YamlLint | Lints and auto-fixes YAML files |

Each tool's individual design document (`docs/design/ots/tools/{tool-name}.md`) records its
Purpose, Features Used, and Integration Pattern. Each tool's requirements and verification evidence
are recorded in `docs/reqstream/ots/tools/{tool-name}.yaml` and
`docs/verification/ots/tools/{tool-name}.md` respectively.
