## VersionMark Verification

This document provides the verification evidence for the `VersionMark` OTS software item.

### Required Functionality

DemaConsulting.VersionMark reads version metadata for each dotnet tool used in the pipeline and
writes a versions markdown document included in the release artifacts. It runs in the same CI
pipeline that produces the TRX test results.

### Verification Approach

VersionMark is verified by two complementary layers of evidence. First, the CI pipeline runs
`versionmark --validate --results *.trx` in each build job, exercising VersionMark's built-in
self-validation suite and recording results for ReqStream. The self-validation scenarios below are
the requirement evidence.

Second, the `quality-checks`, `build`, `integration-test`, and `build-docs` jobs each run
`versionmark --capture` to collect tool-version JSON files (the `codeql` job does not capture
versions), and the build-docs job runs `versionmark --publish` to produce
`docs/build_notes/generated/versions.md`. FileAssert asserts directly on that Markdown file
(`VersionMark_VersionsReport`): it exists, is not empty, and contains the `Tool Versions` heading and
at least one captured tool entry. The file is then included in the Build Notes document compiled by
PrintMark, and FileAssert asserts that the PDF exists and contains `Build Notes`
(`PrintMark_BuildNotesPdf`); that assertion is downstream integration evidence only, because PrintMark
or FileAssert can fail independently of VersionMark. A failure of the capture or publish step is a
failure of the VersionMark command itself (non-zero exit), and the file assertion covers its output.

### Test Scenarios

#### VersionMark_CapturesVersions

**Scenario**: VersionMark reads version metadata for each dotnet tool defined in the pipeline.

**Expected**: Exits 0 and captures version data for every tool.

**Requirement coverage**: `PrintMark-OTS-VersionMark`.

#### VersionMark_GeneratesMarkdownReport

**Scenario**: VersionMark self-validation writes a versions Markdown document from captured data.

**Expected**: Exits 0 and produces a non-empty versions Markdown file.

**Requirement coverage**: `PrintMark-OTS-VersionMark`.

#### VersionMark_VersionsReport

**Scenario**: After the CI step that publishes the captured tool versions, FileAssert checks the
generated `docs/build_notes/generated/versions.md`.

**Expected**: The file exists once, is not empty, and contains the `Tool Versions` heading and at
least one captured tool entry.

**Requirement coverage**: `PrintMark-OTS-VersionMark`.

#### VersionMark_LintPassesForValidConfig

**Scenario**: VersionMark self-validation exercises lint mode against a valid `.versionmark.yaml`
config.

**Expected**: Exits 0 and reports no errors.

**Requirement coverage**: `PrintMark-OTS-VersionMark-Lint`.

#### VersionMark_LintReportsErrorsForInvalidConfig

**Scenario**: VersionMark self-validation exercises lint mode against a malformed config with
deliberate errors.

**Expected**: Correctly identifies and reports the configuration errors.

**Requirement coverage**: `PrintMark-OTS-VersionMark-Lint`.

### Requirements Coverage

- **`PrintMark-OTS-VersionMark`**: VersionMark_CapturesVersions, VersionMark_GeneratesMarkdownReport,
  VersionMark_VersionsReport
- **`PrintMark-OTS-VersionMark-Lint`**: VersionMark_LintPassesForValidConfig,
  VersionMark_LintReportsErrorsForInvalidConfig
