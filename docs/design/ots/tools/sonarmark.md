## SonarMark

### Purpose

DemaConsulting.SonarMark is used to retrieve quality-gate and metrics data from SonarCloud and
render it as a markdown report. It was chosen because it lets the pipeline include SonarCloud's
quality-gate status, issues, and hot-spots directly in the release artifact documentation set,
next to SarifMark's CodeQL report.

### Features Used

- Quality-gate status retrieval from the SonarCloud API
- Issues retrieval from the SonarCloud API
- Hot-spots retrieval from the SonarCloud API
- Markdown report generation combining quality-gate, issues, and hot-spots data

### Integration Pattern

SonarMark is invoked as a `dotnet tool` (`dotnet sonarmark`) from `.github/workflows/build.yaml`
after the SonarCloud analysis step, to generate `docs/code_quality/generated/sonar-quality.md`.
It is a stateless CLI invocation — each run reads its inputs, writes its markdown report, and exits;
there is no initialization, configuration object, or disposal step beyond the arguments supplied on
each invocation. The tool has two modes that this item keeps apart:

- **Live report mode** (the CI report step): the run queries the live SonarCloud API. The invocation
  supplies the server (`--server https://sonarcloud.io`), the project key (`--project-key`), the branch
  (`--branch`), the access token (`--token`, from the `SONAR_TOKEN` secret), the report path
  (`--report`), and the heading depth (`--depth 1`).
- **Self-validation mode** (`--validate --results`): the run uses built-in mock SonarCloud data, does
  not contact the server, and writes the self-validation results (TRX) that ReqStream consumes as the
  requirement evidence.

#### Failure Handling

Every failure that the tool expects prints an error message and exits with code 1, and a non-zero exit fails the CI
step, so the pipeline stops. The failure classes are:

- **Missing or invalid arguments** (no server, no project key, a bad depth): an error message, exit code 1.
- **Server unreachable, or a response that is not from SonarCloud**: `Error: ...`, exit code 1.
- **Authentication or authorization failure** (HTTP 401, 403, or 404): the HTTP error, exit code 1; check the token and
  the project key.
- **Report cannot be written** (`Failed to write report`): the error, exit code 1.
- **Quality gate has the status ERROR**: the report is written and the exit code is 0, unless `--enforce` is given
  (then 1). The repository does not pass `--enforce`, so a failed gate does not fail the step; the status is in the
  report.
An unexpected error ends the process with the exit code of the .NET runtime rather than 1; any
non-zero exit fails the CI step.
