# Shared Package Integration Design

This document describes the overall Shared Package consumption strategy for the PrintMark repository.

## Overview

A Shared Package is a software package produced by a different repository of the same program and consumed here as a
dependency. This repository references a Shared Package by its advertised features, not by its internal design or
source; traceability to program-level requirements runs through the top-level project (the PrintMarkLibrary and
PrintMarkTool systems), not directly between repositories. A Shared Package is part of the system that uses it in the
SysML2 model (`docs/sysml2/model/shared.sysml`).

PrintMark has four Shared Packages so far:

| Shared Package | Used By | Purpose |
| --- | --- | --- |
| PdfKit | PrintMarkLibrary | Writes the tagged PDF: fonts, vectors, navigation, PDF/A-3, signatures (*pdf-kit.md*) |
| Fonts | PrintMarkLibrary | Liberation, Noto, Montserrat fonts, licenses, family resolution, fallback (*fonts.md*) |
| FileScope | PrintMarkLibrary, PrintMarkTool | Safe file access with a caller-chosen link policy (*file-scope.md*) |
| CanvasNet | PrintMarkLibrary | Draws pictures to pixels, writes diagrams as SVG, decodes rasters (*canvas-net.md*) |

## Consumption Strategy

- **Reference by features.** The requirements of a Shared Package (`docs/reqstream/shared/{package-name}.yaml`) name
  only the advertised features that PrintMark relies on, one requirement per feature, each with a justification and each
  a child of the PrintMarkLibrary or PrintMarkTool requirement that uses the feature, so that traceability from the
  system requirements to the tests passes through them.
- **Verify through the consumer.** A Shared Package has no test project here. Its requirements are verified by tests of
  this repository that exercise the features end to end (see *Shared Package Verification Evidence*); the direct tests
  of a package are in `test/OtsSoftwareTests`.
- **Stable dependencies only.** Every Shared Package is a stable release, so a stable `DemaConsulting.PrintMark` can be
  packed and released. A prerelease dependency would make the pack step fail with warning NU5104 for a stable version
  (an error in this repository), so a Shared Package is adopted only as a stable release; see the release process in
  `CONTRIBUTING.md`.
- **Upgrades.** The packages are referenced by plain minimum versions in the project files of the library, the tool, and
  the test projects (the versions of one package must match). Upgrading one requires updating all of them, re-running
  the tests, and a review of the integration design of the package.
