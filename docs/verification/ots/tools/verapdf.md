## veraPDF Verification

This document provides the verification evidence for the veraPDF OTS tool. Requirements for this OTS tool are defined
in the veraPDF OTS Software Requirements document.

### Required Functionality

veraPDF validates PDF files against the PDF/A-3a, PDF/A-3b, PDF/A-3u, and PDF/UA-1 validation profiles and reports the
profile, the compliance, and the failed rules in an XML report. It is the independent validator of the PDF/A-3 and
PDF/UA-1 output of PrintMark.

### Verification Approach

veraPDF has no self-validation, so it is verified by the evidence of its CI run in the `pdfa-validation` job. The job
compiles the eight sample projects with the packaged `printmark` tool at the levels `a3a` (three samples), `a3b` (two),
and `a3u` (three), validates each file against its PDF/A-3 profile and against PDF/UA-1, and compiles a sample without
PDF/A as a negative control that is validated against PDF/A-3b. The helper `.github/verapdf/validate.ps1` writes one XML
report per file and profile and fails on an exit code of veraPDF other than 0 or 1. Then
`dotnet fileassert --results artifacts/fileassert-verapdf-samples.trx verapdf-samples` asserts on the reports, file by
file and with exact counts, so a report that is missing or an extra one fails the test:

- The compliant samples show that each profile ran (the `profileName` of the report), that the file is compliant
  (`isCompliant="true"`, no failed rule and no failed check), and that no file failed to parse.
- The negative control shows that veraPDF does not accept every file: the sample without a PDF/A identification is
  reported as not compliant, and the failed rule 6.6.4 (the PDF/A version and conformance level shall be specified) is
  named. Without this control the compliant verdicts would prove nothing.

The control covers the PDF/A-3b profile. The repository has no deliberately non-conforming PDF/UA file, so this review
provides no evidence that veraPDF detects a PDF/UA-1 violation. The PDF/A control shows that the tool rejects
non-conforming input; it is not evidence that PDF/UA-1 failures are detected, and no violation detection is claimed for
that profile.

The job runs the pinned image on Ubuntu with Docker, which is also the engine of the VersionMark capture; a local run
may use Podman with `-Engine podman` on the helper (`podman run --rm printmark-verapdf --version` shows the version of
the image). The version of the validator is the pin of the Dockerfile that the VersionMark capture reports in the build
notes; this document states no version.

The helper also fails on a malformed or contradictory report: it accepts a report only when it holds exactly one
validation report for the requested profile, with the verdict `true` or `false`, numeric failed rule and failed check
counts, and a verdict that agrees with the exit code of veraPDF and the counts. This holds in the negative control too,
where a broken report must not pass as a non-compliant file.

The `validate-documents` job validates the nine PDF documents of the project against PDF/A-3u and PDF/UA-1 after
ReqStream ran, and a guard step fails first, with a diff, when the downloaded documents differ from the expected nine.
Its FileAssert tests (`VeraPdf_Documents_PdfA3u_Compliant` and `VeraPdf_Documents_PdfUa1_Compliant`, tag
`verapdf-documents`) are a gate on the documents and not requirement evidence, so no requirement lists them. The same
holds for the validation of the requirements document and the trace matrix by FileAssert.

### Test Scenarios

#### VeraPdf_Samples_PdfA3a_Compliant

**Scenario**: veraPDF validates the three samples compiled as PDF/A-3a against the PDF/A-3a profile.

**Expected**: Three reports exist, each for the profile `PDF/A-3a validation profile`, compliant with no failed rule and
no failed check, and with no file that failed to parse.

**Requirement coverage**: `PrintMark-OTS-VeraPdf-PdfA3a`.

#### VeraPdf_Samples_PdfA3b_Compliant

**Scenario**: veraPDF validates the two samples compiled as PDF/A-3b against the PDF/A-3b profile.

**Expected**: Two reports exist, each for the profile `PDF/A-3b validation profile`, compliant with no failed rule and
no failed check, and with no file that failed to parse.

**Requirement coverage**: `PrintMark-OTS-VeraPdf-PdfA3b`.

#### VeraPdf_Samples_PdfA3u_Compliant

**Scenario**: veraPDF validates the three samples compiled as PDF/A-3u, one of them with its sources embedded as
attachments and with an SVG figure whose filtered element is an RGB image with a soft mask, against the PDF/A-3u
profile.

**Expected**: Three reports exist, each for the profile `PDF/A-3u validation profile`, compliant with no failed rule and
no failed check, and with no file that failed to parse.

**Requirement coverage**: `PrintMark-OTS-VeraPdf-PdfA3u`.

#### VeraPdf_Samples_PdfUa1_Compliant

**Scenario**: veraPDF validates all eight samples against the PDF/UA-1 profile.

**Expected**: Eight reports exist, each for the profile `PDF/UA-1 validation profile`, compliant with no failed rule and
no failed check, and with no file that failed to parse.

**Requirement coverage**: `PrintMark-OTS-VeraPdf-PdfUa1`.

#### VeraPdf_Samples_NoPdfA_Detected

**Scenario**: veraPDF validates a sample compiled with `--pdfa none` against the PDF/A-3b profile.

**Expected**: One report exists for the profile `PDF/A-3b validation profile`, reports the file as not compliant with at
least one failed rule, names the failed rule with the clause 6.6.4, and no file failed to parse.

**Requirement coverage**: `PrintMark-OTS-VeraPdf-ViolationReport`, `PrintMark-OTS-VeraPdf-ViolationRule`.

### Requirements Coverage

- **`PrintMark-OTS-VeraPdf-PdfA3a`**: VeraPdf_Samples_PdfA3a_Compliant
- **`PrintMark-OTS-VeraPdf-PdfA3b`**: VeraPdf_Samples_PdfA3b_Compliant
- **`PrintMark-OTS-VeraPdf-PdfA3u`**: VeraPdf_Samples_PdfA3u_Compliant
- **`PrintMark-OTS-VeraPdf-PdfUa1`**: VeraPdf_Samples_PdfUa1_Compliant
- **`PrintMark-OTS-VeraPdf-ViolationReport`**: VeraPdf_Samples_NoPdfA_Detected
- **`PrintMark-OTS-VeraPdf-ViolationRule`**: VeraPdf_Samples_NoPdfA_Detected

The quality requirements `Quality-PdfA3Validation` (the three PDF/A-3 requirements), `Quality-PdfUaValidation` (the
PDF/UA-1 requirement), and `Quality-PdfValidationControl` (the two violation requirements) group these requirements, so
their evidence is the evidence listed above. The job ordering, the sample counts, and the construction of the negative
control are described in the verification approach above and in the design document, not in the requirements.
