## FileAssert Verification

This document provides the verification evidence for the FileAssert OTS software item. Requirements
for this OTS item are defined in the FileAssert OTS Software Requirements document.

### Required Functionality

DemaConsulting.FileAssert asserts, from a configuration file, that the generated files (PDF documents, SVG diagrams, and
NuGet packages) exist in the expected number and contain the expected content, exits with code 1 when an assertion
fails, and writes the test outcomes as a results file. It provides evidence that PrintMark produced the documents and
independently confirms file assertion is functioning. Self-validation proves the tool itself is operational before
ReqStream consumes the results.

### Verification Approach

FileAssert is verified by two complementary layers of evidence. First, the CI pipeline runs
`fileassert --validate --results artifacts/fileassert-self-validation.trx` in the build-docs job after the document
assertions and before the requirements report, exercising FileAssert's built-in self-validation suite (one test for each
kind of check) and recording functional test results for ReqStream. The self-validation scenarios below are the
requirement evidence.

Second, FileAssert is used throughout the pipeline to validate the generated outputs. These assertions are integration
evidence, and they run in two groups:

- **Before ReqStream**: the SonarScanner analysis and the NuGet packages in the build job, the veraPDF reports of the
  samples in the pdfa-validation job (they are also the evidence for the veraPDF requirements), and in the build-docs
  job the Build Notes, Code Quality, Review Plan, Review Report, Design, Verification, and User Guide documents. Their
  results are in the TRX files that `reqstream --enforce` reads.
- **After ReqStream**: the Requirements and Trace Matrix documents, which ReqStream and PrintMark can only produce after
  the report step, and the veraPDF reports of the nine documents in the validate-documents job, which validates the
  documents after build-docs. These assertions confirm the final outputs and run after the traceability gate.

If FileAssert were non-functional, the assertion steps would fail or produce incorrect results, so a passing CI build is
also transitive evidence that FileAssert asserted document content at each stage of the pipeline.

### Test Scenarios

#### FileAssert_Results

**Scenario**: FileAssert self-validation exercises the `--results` option, generating TRX test
results containing both passing and failing outcomes.

**Expected**: Writes a TRX results file with correctly classified pass and fail entries.

**Requirement coverage**: `PrintMark-OTS-FileAssert-Results`.

#### FileAssert_File

**Scenario**: FileAssert self-validation runs a test configuration that uses a glob pattern and an expected file count
to assert file existence, once for a present and once for a missing file.

**Expected**: Passes when the specified file is present in the expected number and fails when it is missing.

**Requirement coverage**: `PrintMark-OTS-FileAssert-Count`, `PrintMark-OTS-FileAssert-FailureExit`.

#### FileAssert_Text

**Scenario**: FileAssert self-validation runs a test configuration that uses a `contains` assertion to verify file
content, once for present and once for absent text.

**Expected**: Passes when the specified content is present and fails when it is absent.

**Requirement coverage**: `PrintMark-OTS-FileAssert-Text`, `PrintMark-OTS-FileAssert-FailureExit`.

#### FileAssert_Html

**Scenario**: FileAssert self-validation runs a test configuration that counts the elements of an HTML document with an
XPath query.

**Expected**: Passes when the element count matches the expected count.

**Requirement coverage**: `PrintMark-OTS-FileAssert-Html`.

#### FileAssert_Pdf

**Scenario**: FileAssert self-validation runs a test configuration that checks the metadata, the page count, and the
page text of a PDF file.

**Expected**: Passes when the metadata, the page count, and the text meet the assertions.

**Requirement coverage**: `PrintMark-OTS-FileAssert-Pdf`.

#### FileAssert_Xml

**Scenario**: FileAssert self-validation runs a test configuration that counts the elements of an XML document with an
XPath query (the same mechanism as the SVG check that the generated diagrams are well-formed documents).

**Expected**: Passes when the element count matches the expected count.

**Requirement coverage**: `PrintMark-OTS-FileAssert-Xml`.

#### FileAssert_Zip

**Scenario**: FileAssert self-validation runs a test configuration that checks the entries of a zip archive with the
same assertions as files.

**Expected**: Passes when the expected entries are present.

**Requirement coverage**: `PrintMark-OTS-FileAssert-Zip`.

### Requirements Coverage

- **`PrintMark-OTS-FileAssert-Count`**: FileAssert_File
- **`PrintMark-OTS-FileAssert-Text`**: FileAssert_Text
- **`PrintMark-OTS-FileAssert-Pdf`**: FileAssert_Pdf
- **`PrintMark-OTS-FileAssert-Html`**: FileAssert_Html
- **`PrintMark-OTS-FileAssert-Results`**: FileAssert_Results
- **`PrintMark-OTS-FileAssert-FailureExit`**: FileAssert_File, FileAssert_Text
- **`PrintMark-OTS-FileAssert-Xml`**: FileAssert_Xml
- **`PrintMark-OTS-FileAssert-Zip`**: FileAssert_Zip
