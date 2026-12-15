## ReviewMark Verification

This document provides the verification evidence for the ReviewMark OTS software item. Requirements
for this OTS item are defined in the ReviewMark OTS Software Requirements document.

### Required Functionality

DemaConsulting.ReviewMark reads the `.reviewmark.yaml` configuration and the review evidence store
and writes a review plan and a review report documenting file review coverage and currency. It runs
in the same CI pipeline that produces the TRX test results.

### Verification Approach

ReviewMark is verified by two complementary layers of evidence. First, the CI pipeline runs
`reviewmark --validate --results artifacts/reviewmark-self-validation.trx`, which exercises
ReviewMark's built-in self-validation suite against test review configurations and records
results for ReqStream. The self-validation scenarios below are the requirement evidence.

Second, the pipeline invokes ReviewMark to generate
`docs/code_review_plan/generated/plan.md` and `docs/code_review_report/generated/report.md`.
PrintMark compiles each to PDF, and FileAssert asserts the content of both PDF files
(`PrintMark_ReviewPlanPdf`, `PrintMark_ReviewReportPdf`). These assertions are downstream integration
evidence. The CI invocation does not pass `--enforce` yet (enforcement is pending the review evidence on the
`reviews` branch), so the integration run does not prove review currency; enforcement is verified by the
`ReviewMark_Enforce` self-validation scenario only.

### Test Scenarios

#### ReviewMark_ReviewPlanGeneration

**Scenario**: ReviewMark self-validation uses `--definition` and `--plan` to generate a review plan
from a test configuration.

**Expected**: Exits 0 and produces a non-empty review plan markdown file.

**Requirement coverage**: `PrintMark-OTS-ReviewMark`.

#### ReviewMark_ReviewReportGeneration

**Scenario**: ReviewMark self-validation uses `--definition` and `--report` to generate a review
report from a test configuration and evidence store.

**Expected**: Exits 0 and produces a non-empty review report.

**Requirement coverage**: `PrintMark-OTS-ReviewMark-Report`.

#### ReviewMark_IndexScan

**Scenario**: ReviewMark self-validation uses `--index` to scan PDF evidence files and write an
`index.json` catalog.

**Expected**: Exits 0 and produces a correctly structured `index.json`.

**Requirement coverage**: `PrintMark-OTS-ReviewMark-IndexScan`.

#### ReviewMark_WorkingDirectoryOverride

**Scenario**: ReviewMark self-validation uses `--dir` to override the working directory for file
operations.

**Expected**: Exits 0 and resolves paths relative to the specified directory.

**Requirement coverage**: `PrintMark-OTS-ReviewMark-DirectoryOverride`.

#### ReviewMark_Enforce

**Scenario**: ReviewMark self-validation uses `--enforce` against a configuration with review
issues.

**Expected**: Exits with a non-zero exit code when review issues are present.

**Requirement coverage**: `PrintMark-OTS-ReviewMark-Enforce`.

#### ReviewMark_Elaborate

**Scenario**: ReviewMark self-validation uses `--elaborate` to print a Markdown elaboration of a
named review set.

**Expected**: Exits 0 and prints the review-set ID, fingerprint, and file list.

**Requirement coverage**: `PrintMark-OTS-ReviewMark-Elaborate`.

#### ReviewMark_Lint

**Scenario**: ReviewMark self-validation uses `--lint` to validate a definition file and report
issues.

**Expected**: Exits non-zero and outputs at least one reported issue identifying a structural or
semantic error in the test definition that contains known errors.

**Requirement coverage**: `PrintMark-OTS-ReviewMark-Lint`.

### Requirements Coverage

- **`PrintMark-OTS-ReviewMark`**: ReviewMark_ReviewPlanGeneration
- **`PrintMark-OTS-ReviewMark-Report`**: ReviewMark_ReviewReportGeneration
- **`PrintMark-OTS-ReviewMark-IndexScan`**: ReviewMark_IndexScan
- **`PrintMark-OTS-ReviewMark-Enforce`**: ReviewMark_Enforce
- **`PrintMark-OTS-ReviewMark-Elaborate`**: ReviewMark_Elaborate
- **`PrintMark-OTS-ReviewMark-Lint`**: ReviewMark_Lint
- **`PrintMark-OTS-ReviewMark-DirectoryOverride`**: ReviewMark_WorkingDirectoryOverride
