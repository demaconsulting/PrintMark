## ReqStream Verification

This document provides the verification evidence for the `ReqStream` OTS software item.

### Required Functionality

DemaConsulting.ReqStream processes requirements.yaml and the TRX test-result files to produce a requirements report,
justifications document, and traceability matrix. When run with `--enforce`, it exits with a non-zero code if any
requirement lacks test evidence, and with `--lint --enforce` it exits with a non-zero code for an orphaned requirement,
making unproven and unneeded requirements build-breaking conditions.

### Verification Approach

ReqStream is verified by two complementary layers of evidence. First, the CI pipeline runs
`reqstream --validate --results artifacts/reqstream-self-validation.trx`, which exercises ReqStream's built-in
self-validation suite against internal test requirements and records results. The self-validation scenarios below are
the requirement evidence; requirement-to-test coverage is tracked by the ReqStream trace matrix, not in this document.

Second, the pipeline and `lint.ps1` run ReqStream on the real requirements as integration evidence, in two separate
gates. The lint and orphan gate (`reqstream --lint --enforce`) fails on a structural problem or an orphan. The report and
test-evidence gate (`reqstream --enforce` with `requirements.yaml` and all accumulated TRX test-evidence files) generates
`requirements.md`, `justifications.md`, and `trace_matrix.md`, and fails when a requirement lacks passing test evidence.
If ReqStream failed or produced no output, the subsequent PrintMark compilation step would fail. A passing CI build
therefore shows that ReqStream processed the project's real requirements and found complete test coverage.

### Test Scenarios

#### ReqStream_RequirementsProcessing

**Scenario**: ReqStream self-validation loads and processes a set of requirements YAML files.

**Expected**: Correctly loads and parses all requirements.

**Requirement coverage**: `PrintMark-OTS-ReqStream`.

#### ReqStream_TraceMatrix

**Scenario**: ReqStream self-validation generates a trace matrix from requirements and TRX test
results.

**Expected**: Produces a correctly linked trace matrix.

**Requirement coverage**: `PrintMark-OTS-ReqStream-TraceMatrix`.

#### ReqStream_ReportExport

**Scenario**: ReqStream self-validation exports a requirements report and a justifications document to Markdown
files.

**Expected**: Produces a correctly formatted requirements report and justifications document.

**Requirement coverage**: `PrintMark-OTS-ReqStream-Report`.

#### ReqStream_TagsFiltering

**Scenario**: ReqStream self-validation filters requirements by tags.

**Expected**: Returns only requirements matching the specified tags.

**Requirement coverage**: `PrintMark-OTS-ReqStream-Filter`.

#### ReqStream_EnforcementMode

**Scenario**: ReqStream self-validation exercises enforcement mode where all requirements have test
coverage.

**Expected**: Exits 0; would exit non-zero if any requirement lacked coverage.

**Requirement coverage**: `PrintMark-OTS-ReqStream`.

#### ReqStream_OrphanDetection

**Scenario**: ReqStream self-validation lints a requirements file with root tags in which one requirement is not
reachable from any root-tagged requirement.

**Expected**: Reports the requirement as an orphan, and exits non-zero when run with `--enforce`.

**Requirement coverage**: `PrintMark-OTS-ReqStream-Orphan`.

#### ReqStream_Lint

**Scenario**: ReqStream self-validation exercises lint mode against a requirements file with
deliberate issues.

**Expected**: Correctly identifies and reports the issues, one line per problem, and exits with code 1.

**Requirement coverage**: `PrintMark-OTS-ReqStream-Lint`.

