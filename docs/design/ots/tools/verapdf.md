## veraPDF

### Purpose

veraPDF is the open-source validator for PDF/A (ISO 19005) and PDF/UA (ISO 14289) maintained by the veraPDF
Consortium and the Open Preservation Foundation. It was chosen because it is the reference validator that archives and
accessibility auditors use, so it is the independent check of the PDF/A-3 and PDF/UA-1 output of PrintMark. The
conformance checkers of the PDF library (`PdfAChecker` and `PdfUaChecker`, which PrintMark runs after each compile)
report the common violations and are not validators of the standards; veraPDF is. The use is limited to a check in the
build of this repository: the library never claims that a file is conformant, and the result applies to the sample
documents and the documents of the project, not to every possible input.

### Features Used

- The command-line application (`verapdf`), delivered as the official Docker image `verapdf/cli` (its entry point is
  `verapdf`), run with the option that selects the validation profile (`3a`, `3b`, `3u`, or `ua1`), and with
  `--format mrr` for the machine-readable XML report
- The report attributes `profileName`, `isCompliant`, `failedRules`, `failedChecks`, and `failedToParse`, and the
  `clause` of a failed rule

### Integration Pattern

veraPDF runs as a Docker image, so the validation runs on Ubuntu runners only, in two jobs of
`.github/workflows/build.yaml`. The image is the official `verapdf/cli` image that the veraPDF organization publishes
from <https://github.com/veraPDF/veraPDF-apps>. It is pinned by version and digest in `.github/verapdf/Dockerfile`,
which contains only a `FROM verapdf/cli:<version>@sha256:<digest>` line (the Dockerfile holds the current pin); the
digest is the integrity check of the image content.
Dependabot (`docker` ecosystem for `/.github/verapdf` in `.github/dependabot.yml`) proposes updates to the version and
refreshes the digest of the same version, and a pull request runs the validation before it is merged. Do not extend the
Dockerfile.

The helper `.github/verapdf/validate.ps1` (PowerShell 7, which runs the same way on the Linux runner and on a
development machine) does the work. With `-Prepare` it builds the image (`docker build --tag printmark-verapdf
.github/verapdf`, three attempts because the pull from Docker Hub can fail transiently) and prints the version. Without
it, the helper runs the container engine (`docker` or `podman`, whichever is installed, or the one that `-Engine` names;
CI uses Docker) once per file and profile with `--format mrr`, writes
the XML report `{file name as a slug}-{profile}.xml` without a byte order mark, and accepts only the exit codes 0 and 1
of veraPDF (all files compliant, or at least one not compliant). Any other exit code, and a missing, empty, or
unparsable report, or a file that failed to parse, fails the step. A report is also rejected when it is malformed or
contradictory: it must hold exactly one validation report, for the requested profile (the `profileName` of that
profile), with the verdict `true` or `false` and numeric failed rule and failed check counts, and the verdict must agree
with the exit code and the counts (compliant only with exit code 0 and no failed rule or check; not compliant only with
exit code 1 and at least one failed rule). This holds in the negative control too. The helper then prints one line per
file and, for a
file that is not compliant, one line per failed rule (clause, number of failed checks, and description) to the log, to
the GitHub step summary, and to a summary file next to the reports. It validates all files before it fails. With
`-ExpectNonCompliant` (the negative control) it fails when a file is reported as compliant.

The job `pdfa-validation` needs the `build` job and runs before `build-docs`. It installs the `printmark` tool from the
package of the build, like the integration test, and compiles the eight projects of `samples/` with an explicit level
for each (`a3a` for three, `a3b` for two, and `a3u` for three, so that all three levels are validated) and with
`--strict`; the `technical-build-notes` sample also embeds its Markdown sources as PDF/A-3 attachments. A guard step
fails when the table of samples and levels differs from the `samples/` folder. The job validates each file against its
PDF/A-3 profile and against `ua1`. The negative control compiles a sample with `--pdfa none`, so that it carries no
PDF/A identification, and validates it against `3b`, where veraPDF must report it as not compliant. FileAssert (tag
`verapdf-samples` in `.fileassert.yaml`) judges the reports with exact file counts, and the control for the failed rule
6.6.4, and writes the results to the `artifacts-pdfa` artifact together with the VersionMark capture of the tools
(`dotnet git fileassert printmark verapdf`). Because `build-docs` needs this job, ReqStream consumes these results as
evidence. The reports (XML and summaries) go to the separate artifact `verapdf-reports-samples`, which is not prefixed
`artifacts-` so that `build-docs` does not merge it into its `artifacts` folder; it is uploaded also when a validation
fails.

The job `validate-documents` needs `build-docs`, downloads the `documents` artifact, and validates all nine PDF
documents (each is compiled as PDF/A-3u) against `3u` and `ua1` with the same image and helper. A guard step first
fails, with a diff, when the downloaded set of documents differs from the list of the nine expected file names; the list
and the counts of the `verapdf-documents` tests in `.fileassert.yaml` are the two places to update when a document is
added or removed. FileAssert (tag `verapdf-documents`) requires exactly nine reports for each profile; the counts are
static because the FileAssert configuration cannot take a manifest, and they are the deliberate guard that a dropped or
an extra report fails the gate. This job runs after ReqStream, so its results are a gate that fails the build and are
not requirement evidence; no requirement lists these tests. The reports go to the artifact `verapdf-reports-documents`.

veraPDF has no self-validation, so the FileAssert verdicts on its reports are the OTS evidence. The version of veraPDF
is captured with VersionMark (`verapdf` in `.versionmark.yaml`, from `docker run --rm printmark-verapdf --version`) and
appears in the build notes. The capture and CI use Docker; a local run may use Podman with `-Engine podman` on the
helper (and `podman run --rm printmark-verapdf --version` to show the version of the local image).

To run the validation on a development machine, build the image with `pwsh .github/verapdf/validate.ps1 -Prepare`
(add `-Engine podman` for Podman, here and in each later helper call),
compile a sample with the tool (for example `printmark --project samples/formal-report/printmark.yaml --pdfa a3u
--output artifacts/pdfa-local/formal-report.pdf`), and run
`pwsh .github/verapdf/validate.ps1 -Flavor 3u -Path artifacts/pdfa-local/formal-report.pdf -ReportDir
artifacts/verapdf/local`. Add a sample or a document by updating the table of samples in the workflow and the counts of
the tests in `.fileassert.yaml`.

### Limits

- The pinned digest keeps the result from changing without a pull request; the Docker Hub pull is a dependency of the
  build (retried three times).
- A Dependabot update of veraPDF may change a rule outcome and then fails its pull request, which is intended. The
  negative control asserts non-compliance and the stable ISO clause 6.6.4 only.
- The negative control covers the PDF/A-3b profile only. The repository has no deliberately non-conforming PDF/UA
  fixture, so the veraPDF review provides no evidence that PDF/UA-1 violations are detected.
- The validation applies to the sample documents and the documents of the project and does not certify any other
  document.
