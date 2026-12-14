# OTS Integration Design

This document describes the overall Off-The-Shelf (OTS) integration strategy for the PrintMark repository.

## Overview

OTS items fall into two categories:

- **Runtime OTS items** are linked into a package and ship with it. PrintMarkLibrary has two: **Markdig**, the
  Markdown parser used by the `MarkdownParser` unit, and **Liberation Fonts**, the bundled typefaces named by the
  default theme and embedded in the output. Each has an individual design document (`docs/design/ots/{ots-name}.md`) and
  is verified by a test file in `test/OtsSoftwareTests/`. PrintMarkTool has two more: **HelpCards**, which serves the
  built-in `help` command, and **TestResults**, which writes the self-validation results. They are verified through
  the tests of the tool itself. The package references for analyzers, SourceLink, SBOM generation, and ApiMark are
  private build-time assets that do not flow to consumers.
- **OTS tools** build, test, document, and check the library and the tool but never ship. Each one provides a
  stage of the documentation, requirements-traceability, testing, linting, and quality-reporting
  pipeline invoked by `build.ps1`, `lint.ps1`, `fix.ps1`, and the `.github/workflows/build.yaml` CI
  workflow. They are the parts of the `Toolchain` in `docs/sysml2/model/tools.sysml`:

![OTS Tools](ToolchainView.svg)

## Runtime OTS Items

| OTS Item | Purpose |
| --- | --- |
| Markdig | Parses Markdown source text into a typed syntax tree (see *markdig.md*) |
| Liberation Fonts | Bundled typefaces for the default appearance, embedded in the output (see *liberation-fonts.md*) |
| HelpCards | Serves the built-in `help` command of the tool from help cards in its assembly (see *help-cards.md*) |
| TestResults | Writes the self-validation results of the tool as TRX or JUnit XML (see *test-results.md*) |

## OTS Tools

| OTS Tool | Purpose |
| --- | --- |
| ApiMark | Generates the Markdown API reference packed into the NuGet package |
| BuildMark | Generates build-notes documentation from GitHub Actions metadata |
| CanvasNet | Renders the diagrams and pictures of the documents through its Pandoc filter |
| FileAssert | Validates generated documents (HTML/PDF) against acceptance criteria |
| LintMark | Lints and auto-fixes Markdown files |
| Pandoc | Converts Markdown documentation to HTML |
| ReqStream | Enforces requirements-to-test traceability |
| ReviewMark | Enforces file review coverage and currency |
| SarifMark | Converts CodeQL SARIF results into a markdown report |
| SonarMark | Generates a SonarCloud quality report |
| SonarScanner | Submits the static analysis and coverage of the build to SonarCloud |
| SysML2Tools | Validates the SysML2 architecture model and renders its views to SVG |
| TextLint | Spell-checks documentation, configuration, and source files |
| VersionMark | Captures and publishes tool-version information |
| WeasyPrint | Converts HTML documentation to PDF |
| xUnit | Discovers and executes unit and integration tests |
| YamlLint | Lints and auto-fixes YAML files |

Each tool's individual design document (`docs/design/ots/tools/{tool-name}.md`) records its
Purpose, Features Used, and Integration Pattern. Each tool's requirements and verification evidence
are recorded in `docs/reqstream/ots/tools/{tool-name}.yaml` and
`docs/verification/ots/tools/{tool-name}.md` respectively.
