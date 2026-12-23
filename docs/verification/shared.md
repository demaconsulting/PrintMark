# Shared Package Verification Evidence

This document describes the overall Shared Package verification strategy for the PrintMark repository.

## Overview

A Shared Package is produced and verified by another repository of the same program, so this repository does not repeat
that verification. It proves instead that the advertised features that PrintMark relies on work as PrintMark needs,
through tests of this repository that exercise them end to end. A Shared Package has no test project of its own. Each
requirement of a Shared Package (`docs/reqstream/shared/{package-name}.yaml`) is mapped to tests in this repository, and
the ReqStream trace matrix records the mapping.

| Shared Package | Verification Approach |
| --- | --- |
| PdfKit | Tests that write and re-read fonts, vector content, pictures, navigation, PDF/A-3, and signatures |
| Fonts | Direct tests of the faces, fallback, and family resolution, and tests of the units that use them |
| FileScope | Direct tests of the package in a scratch folder, and tests of the library and the tool that use a scope |
| CanvasNet | Tests that draw SVG and diagrams (pixels and SVG text), decode rasters, and report broken input |

The layout and rendering units use further PdfKit features, which their own verification documents cover. The library
and the tool use FileScope in every unit that touches a file; the verification documents of those units name the tests.

Each Shared Package has an individual verification document (`docs/verification/shared/{package-name}.md`) that records
the approach and the named test scenarios.
