## ReqStream

### Purpose

DemaConsulting.ReqStream is used to enforce that every requirement in `requirements.yaml` is
linked to passing test evidence. It was chosen because it provides both structural linting of
requirements files and enforcement-mode traceability checking, making incomplete or unproven
requirements a build-breaking condition rather than a manual review task.

### Features Used

- Requirements-file loading and parsing (`requirements.yaml` and its `includes`)
- Trace-matrix generation linking requirements to TRX test-result evidence
- Requirements report and justifications document export to markdown
- Tag-based requirement filtering (`--filter`)
- Enforcement mode (`--enforce`), which exits non-zero when any requirement lacks test evidence
- Orphan detection, which reports each requirement that no root-tagged requirement reaches and, with `--enforce`,
  exits non-zero for it
- Lint mode (`--lint`), which checks requirements YAML files for structural and reference problems

### Integration Pattern

ReqStream is invoked as a `dotnet tool` from two places and in two separate gates:

- **Lint and orphan gate**: `lint.ps1` runs `dotnet reqstream --lint --enforce --requirements requirements.yaml`
  as an early-detection gate. `--lint` checks the structure of the requirements files without reading test results, and
  `--enforce` makes every orphan an error (exit code 1). The gate therefore fails on a requirement that no root-tagged
  requirement reaches.
- **Report and test-evidence gate**: `.github/workflows/build.yaml` runs
  `dotnet reqstream --requirements requirements.yaml --tests "artifacts/**/*.trx" --enforce` with all accumulated TRX
  test-evidence files, to generate `requirements.md`, `justifications.md`, and `trace_matrix.md`, and to fail when any
  requirement lacks passing test evidence.

It is a stateless CLI invocation — each run reads `requirements.yaml` and TRX files, writes its
reports, and exits; there is no initialization, configuration object, or disposal step.
