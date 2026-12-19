# OTS Verification Evidence

This document describes the overall Off-The-Shelf (OTS) verification strategy for the PrintMark repository.

## Overview

Every OTS tool used to build and verify this repository is verified through a combination of
self-validation CLI flags (where the tool provides a `--validate` or equivalent self-test mode)
and pipeline-evidence-based verification (where a passing CI pipeline run, having produced and
validated the expected output at each stage, constitutes proof that the tool executed correctly).
Each tool's individual verification document
(`docs/verification/ots/tools/{tool-name}.md`) records the detailed approach and named test
scenarios.

The runtime OTS items of the library are consumed by it at run time and verified differently: by integration tests in
the fixed repository-level project `test/OtsSoftwareTests/`, one test file per item, that use the item directly (not
through the library) and prove the functionality the library relies on. The runtime OTS items of the tool (HelpCards and
TestResults; HelpCards also serves the help cards of the library) are verified the same way by their own test files in
`test/OtsSoftwareTests/` and, as integration evidence,
by the tool's own tests in `test/DemaConsulting.PrintMark.Tool.Tests/`, which use the real packages through the tool,
in-process and through the built tool. Each item's verification document (`docs/verification/ots/{ots-name}.md`) maps
its requirements to those tests.

## Runtime OTS Items

| OTS Item | Verification Approach |
| --- | --- |
| Markdig | Integration tests that parse Markdown with Markdig directly (`MarkdigTests.cs`) |
| YamlDotNet | Integration tests that parse YAML with YamlDotNet directly (`YamlDotNetTests.cs`) |
| Liberation Fonts | Integration tests that load, measure, and embed the shipped fonts (`LiberationFontsTests.cs`) |
| HelpCards | Package tests with in-memory cards (`HelpCardsTests.cs`), and library and tool tests of the cards |
| TestResults | Package tests (`TestResultsTests.cs`) and tool tests of the TRX and JUnit files the tool writes |

## OTS Tools

| OTS Tool | Verification Approach |
| --- | --- |
| ApiMark | FileAssert assertion on the API reference packed into the NuGet package |
| BuildMark | Self-validation CLI suite plus pipeline evidence via build-notes document |
| CanvasNet | Self-validation CLI suite (render, compare) run in the document build |
| FileAssert | Self-validation CLI suite plus evidence from the assertions on the PDF documents |
| LintMark | Self-validation CLI suite plus pipeline evidence via `lint.ps1 -All` |
| ReqStream | Self-validation CLI suite plus pipeline evidence via --enforce traceability |
| ReviewMark | Self-validation CLI suite plus pipeline evidence via review plan/report |
| SarifMark | Self-validation CLI suite plus pipeline evidence via SARIF markdown report |
| SonarMark | Self-validation CLI suite plus pipeline evidence via SonarCloud report |
| SonarScanner | FileAssert assertion on the `report-task.txt` of the submitted analysis |
| SysML2Tools | Self-validation CLI suite plus pipeline evidence via lint and rendered SVGs |
| TextLint | Self-validation CLI suite plus pipeline evidence via `lint.ps1 -All` |
| veraPDF | FileAssert assertions on the veraPDF reports of the samples, with a negative control; the documents are a gate |
| VersionMark | Self-validation CLI suite plus pipeline evidence via version data |
| xUnit | Self-validation via discovery, execution, and TRX reporting of tests |
| YamlLint | Self-validation CLI suite plus pipeline evidence via `lint.ps1 -All` |
