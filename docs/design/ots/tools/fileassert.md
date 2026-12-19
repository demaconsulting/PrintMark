## FileAssert

### Purpose

DemaConsulting.FileAssert is used to validate generated documents produced during the documentation build and
packaging (PDF files, SVG diagrams, and NuGet packages), asserting that each file exists in the expected number and
contains expected content. It was chosen because it provides a single declarative mechanism for confirming that
PrintMark produced meaningful, correctly formed output for every document of the pipeline.

### Features Used

- File-existence and count assertions (glob-pattern based)
- Text-content assertions (`contains`) against text files and generated PDF files (metadata, page count, page text)
- XML assertions (XPath queries, with `local-name()` for the SVG namespace) that check that the generated SVG diagrams
  are well-formed SVG documents
- HTML assertions (XPath queries) that count the elements of an HTML document
- Zip assertions that check the entries of the NuGet packages
- TRX test-results generation (`--results`) so that FileAssert's own self-validation and the assertions that run before
  ReqStream feed ReqStream traceability; the assertions that run after ReqStream are gates and not evidence

### Integration Pattern

FileAssert is invoked as a `dotnet tool` (`dotnet fileassert`) from `.github/workflows/build.yaml` after each PrintMark
compilation step (Build Notes, Code Quality, Review Plan, Review Report, Design, Verification, User Guide, Requirements,
and Trace Matrix documents) with the tag of the document group, and via `.fileassert.yaml` for its self-validation
configuration. The build job asserts the SonarScanner analysis and the NuGet packages after packing; the
pdfa-validation job asserts the veraPDF reports of the samples (tag `verapdf-samples`) and the validate-documents job
those of the nine documents (tag `verapdf-documents`, after ReqStream); in the build-docs
job the Requirements and Trace Matrix assertions run after ReqStream has generated the final documents, and all other
document assertions run before ReqStream. The assertions that run before ReqStream (and the self-validation) feed
ReqStream; the Requirements and Trace Matrix assertions and the veraPDF document validation of the validate-documents
job run after it and are gates on the final outputs, not evidence. It is a stateless CLI invocation — each run reads a
configuration/target file, asserts, and exits with a pass/fail code (exit code 1 when an assertion fails); there is no
initialization, long-lived configuration object, or disposal step.
