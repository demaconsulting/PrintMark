## SysML2Tools Verification

This document provides the verification evidence for the `SysML2Tools` OTS software item.

### Required Functionality

DemaConsulting.SysML2Tools validates the SysML2 architecture model under `docs/sysml2/` for
syntax and reference errors, and renders each view declared in
`docs/sysml2/views/design-views.sysml` to an SVG diagram embedded in the design documentation.
Both behaviors run in the same CI pipeline that produces the compiled Design document, so a
successful pipeline run is evidence that SysML2Tools executed without error.

### Verification Approach

SysML2Tools is verified by two complementary layers of evidence. First, the CI pipeline runs
`dotnet sysml2tools --validate --results artifacts/sysml2tools-self-validation.trx`, which
exercises the tool's built-in self-test suite against known-good and known-bad model fixtures
and writes a TRX file consumed by `reqstream --enforce`.

Second, `lint.ps1` runs `dotnet sysml2tools lint --strict-unresolved 'docs/sysml2/**/*.sysml'` against the actual
PrintMark model and fails the build on any syntax or reference error. The build-docs job runs
`dotnet sysml2tools render` to produce one SVG file per declared view under `docs/design/generated/`, then PrintMark
compiles `docs/design/*.md`, which embed those SVG files by filename, and FileAssert runs afterwards. FileAssert
directly asserts that the SVG file of every declared view exists and is well-formed XML with an `<svg>` root element
(one test per view, named `SysML2Tools_<ViewName>Svg`, for example `SysML2Tools_SoftwareStructureViewSvg`; the full list
is under Requirements Coverage). A CI build failure at any of these steps is evidence that SysML2Tools did not produce
the required model validation or diagrams against the real model.

### Test Scenarios

#### SysML2Tools_LintSelfTest

**Scenario**: SysML2Tools is invoked with `--validate`, which exercises `lint` against a known-good
and a known-bad model fixture as part of its built-in self-test suite.

**Expected**: Exits 0 with no reported syntax or reference errors for the valid fixture, and
correctly reports an error for the invalid fixture.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Lint`.

#### SysML2Tools_RenderSvgSelfTest

**Scenario**: SysML2Tools is invoked with `--validate`, which exercises `render --format svg`
against a known-good model fixture as part of its built-in self-test suite.

**Expected**: Exits 0 and produces a non-empty SVG file for the fixture's declared view.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_SoftwareStructureViewSvg

**Scenario**: The build-docs CI job runs `dotnet sysml2tools render` against the real PrintMark
model, then FileAssert checks the resulting file at
`docs/design/generated/SoftwareStructureView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element
named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_PrintMarkLibraryViewSvg

**Scenario**: The build-docs CI job runs `dotnet sysml2tools render` against the real PrintMark
model, then FileAssert checks the resulting file at
`docs/design/generated/PrintMarkLibraryView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element
named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_ToolchainViewSvg

**Scenario**: The build-docs CI job runs `dotnet sysml2tools render` against the real PrintMark
model, then FileAssert checks the resulting file at
`docs/design/generated/ToolchainView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element
named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_ThemingViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/ThemingView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_ProjectViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/ProjectView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_NavigationViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/NavigationView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_LayoutViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/LayoutView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_RenderingViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/RenderingView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_RenderingDependenciesViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for
`docs/design/generated/RenderingDependenciesView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_LayoutTextDependenciesViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for
`docs/design/generated/LayoutTextDependenciesView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_LayoutPageDependenciesViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for
`docs/design/generated/LayoutPageDependenciesView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_PrintMarkToolViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/PrintMarkToolView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_CliViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/CliView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_SelfTestViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/SelfTestView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

#### SysML2Tools_CliDependenciesViewSvg

**Scenario**: Same as `SysML2Tools_SoftwareStructureViewSvg`, for `docs/design/generated/CliDependenciesView.svg`.

**Expected**: Exactly one file exists at that path, and it is well-formed XML with a root element named `svg`.

**Requirement coverage**: `PrintMark-OTS-SysML2Tools-Render`.

### Requirements Coverage

- **`PrintMark-OTS-SysML2Tools-Lint`**: SysML2Tools_LintSelfTest
- **`PrintMark-OTS-SysML2Tools-Render`**: SysML2Tools_RenderSvgSelfTest, and the view tests
  SysML2Tools_SoftwareStructureViewSvg, SysML2Tools_PrintMarkLibraryViewSvg, SysML2Tools_ToolchainViewSvg,
  SysML2Tools_ThemingViewSvg, SysML2Tools_ProjectViewSvg, SysML2Tools_NavigationViewSvg,
  SysML2Tools_LayoutViewSvg, SysML2Tools_RenderingViewSvg, SysML2Tools_RenderingDependenciesViewSvg,
  SysML2Tools_LayoutTextDependenciesViewSvg, SysML2Tools_LayoutPageDependenciesViewSvg,
  SysML2Tools_PrintMarkToolViewSvg, SysML2Tools_CliViewSvg, SysML2Tools_SelfTestViewSvg,
  SysML2Tools_CliDependenciesViewSvg
