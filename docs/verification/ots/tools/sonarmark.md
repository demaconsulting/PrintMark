## SonarMark Verification

This document provides the verification evidence for the SonarMark OTS software item. Requirements
for this OTS item are defined in the SonarMark OTS Software Requirements document.

### Required Functionality

DemaConsulting.SonarMark reads the quality-gate status, the issues, and the security hot-spots of a
project from SonarCloud and writes them as a Markdown quality report that is compiled into the Code
Quality document of the release artifacts. It runs in the same CI pipeline that produces the TRX
test results.

### Verification Approach

SonarMark is verified by two complementary layers of evidence. First, the CI pipeline runs
`sonarmark --validate --results artifacts/sonarmark-self-validation.trx`, which exercises
SonarMark's built-in self-validation suite against mock SonarCloud data (no server contact) and
records results for ReqStream. The self-validation scenarios below are the requirement evidence.

Second, the pipeline invokes SonarMark against the live SonarCloud API to generate
`docs/code_quality/generated/sonar-quality.md`. FileAssert asserts directly on that Markdown file
(`SonarMark_QualityReport`): it exists, is not empty, and contains the `Sonar Analysis` heading and
the `Quality Gate Status:` line, so the Sonar-specific content is proven independently of the CodeQL
report. PrintMark then compiles this file (along with the SarifMark output) to PDF, and FileAssert
asserts that the PDF contains expected content (`PrintMark_CodeQualityPdf`). That PDF assertion
checks the CodeQL text only and is downstream integration evidence, not evidence for SonarMark.

### Test Scenarios

#### SonarMark_QualityGateRetrieval

**Scenario**: SonarMark self-validation reads the quality-gate status from mock SonarCloud data.

**Expected**: Exits 0 and retrieves quality-gate data.

**Requirement coverage**: `PrintMark-OTS-SonarMark`.

#### SonarMark_IssuesRetrieval

**Scenario**: SonarMark self-validation reads the issues from mock SonarCloud data.

**Expected**: Exits 0 and retrieves issues data.

**Requirement coverage**: `PrintMark-OTS-SonarMark`.

#### SonarMark_HotSpotsRetrieval

**Scenario**: SonarMark self-validation reads the security hot-spots from mock SonarCloud data.

**Expected**: Exits 0 and retrieves hot-spots data.

**Requirement coverage**: `PrintMark-OTS-SonarMark`.

#### SonarMark_MarkdownReportGeneration

**Scenario**: SonarMark self-validation renders mock quality-gate, issues, and hot-spots data as a Markdown
report.

**Expected**: Exits 0 and produces a non-empty Markdown quality report.

**Requirement coverage**: `PrintMark-OTS-SonarMark`.

#### SonarMark_QualityReport

**Scenario**: After the CI step that runs SonarMark against SonarCloud, FileAssert checks the generated
`docs/code_quality/generated/sonar-quality.md`.

**Expected**: The file exists once, is not empty, and contains the `Sonar Analysis` heading and the
`Quality Gate Status:` line.

**Requirement coverage**: `PrintMark-OTS-SonarMark`.

### Requirements Coverage

- **`PrintMark-OTS-SonarMark`**: SonarMark_QualityGateRetrieval, SonarMark_IssuesRetrieval,
  SonarMark_HotSpotsRetrieval, SonarMark_MarkdownReportGeneration, SonarMark_QualityReport
