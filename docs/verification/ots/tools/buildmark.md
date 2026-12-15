## BuildMark Verification

This document provides the verification evidence for the `BuildMark` OTS software item.

### Required Functionality

DemaConsulting.BuildMark reads the Git history of the clone and the issues and pull requests of its
GitHub origin (through the GitHub API with the token of the CI job) and writes them as a Markdown
build-notes report included in the release artifacts. It runs as part of the same CI pipeline that
produces the TRX test results.

### Verification Approach

BuildMark is verified by two complementary layers of evidence. First, the CI pipeline runs
`buildmark --validate --results artifacts/buildmark-self-validation.trx`, which exercises
BuildMark's built-in self-validation suite against mock data and records results for ReqStream. The
self-validation scenarios below are the requirement evidence.

Second, the pipeline invokes BuildMark with the token of the CI job to generate
`docs/build_notes/generated/build_notes.md`. The CI step succeeds only when BuildMark exits 0, and
FileAssert asserts directly on the generated Markdown file (`BuildMark_BuildNotesReport`): it exists,
is not empty, and contains the BuildMark report headings. PrintMark then compiles this file into a
PDF/A artifact, and FileAssert asserts that the PDF exists, has content, and contains expected text
(`PrintMark_BuildNotesPdf`). The Markdown assertion is the evidence that BuildMark produced the
report; the PDF assertion is downstream integration evidence only, because PrintMark or FileAssert
can fail independently of BuildMark.

### Test Scenarios

#### BuildMark_MarkdownReportGeneration

**Scenario**: BuildMark self-validation generates a Markdown build-notes report from mock repository
data.

**Expected**: Exits 0 and writes a non-empty Markdown report with the version information and the
changes, bugs fixed, and dependency updates sections.

**Requirement coverage**: `PrintMark-OTS-BuildMark`.

#### BuildMark_GitIntegration

**Scenario**: BuildMark self-validation reads version tags and commits from a mock Git history.

**Expected**: Exits 0 and correctly reads version tags and commit history.

**Requirement coverage**: `PrintMark-OTS-BuildMark`.

#### BuildMark_IssueTracking

**Scenario**: BuildMark self-validation processes mock GitHub issues and pull requests.

**Expected**: Exits 0 and correctly fetches and processes mock issues and pull requests.

**Requirement coverage**: `PrintMark-OTS-BuildMark`.

#### BuildMark_KnownIssuesReporting

**Scenario**: BuildMark self-validation includes open bugs in the generated report when requested.

**Expected**: Exits 0 and correctly includes known issues.

**Requirement coverage**: `PrintMark-OTS-BuildMark`.

#### BuildMark_RulesRouting

**Scenario**: BuildMark self-validation assigns mock items to report sections based on label and
type rules.

**Expected**: Exits 0 and correctly routes items to the expected sections.

**Requirement coverage**: `PrintMark-OTS-BuildMark`.

#### BuildMark_BuildNotesReport

**Scenario**: After the CI step that runs BuildMark with the build version, the token of the CI job,
and a report path, FileAssert checks the generated `docs/build_notes/generated/build_notes.md`.

**Expected**: The file exists once, is not empty, and contains the `Build Report` heading and the
`Version Information` section.

**Requirement coverage**: `PrintMark-OTS-BuildMark`.

### Requirements Coverage

- **`PrintMark-OTS-BuildMark`**: BuildMark_MarkdownReportGeneration, BuildMark_GitIntegration,
  BuildMark_IssueTracking, BuildMark_KnownIssuesReporting, BuildMark_RulesRouting,
  BuildMark_BuildNotesReport
