## TestResults

This document describes the integration and usage design for the `TestResults` OTS software item (the
`DemaConsulting.TestResults` NuGet package).

### Purpose

TestResults provides the in-memory test-result model and the TRX and JUnit serializers that the tool uses to write its
self-validation results (`--validate --results <file>`) as a machine-readable file that CI systems and ReqStream
consume. Like the other DEMA Consulting packages that this repository uses, it is produced by another repository and
is treated as an OTS item.

### Features Used

- **`TestResults`**, **`TestResult`**, and **`TestOutcome`** — collect the name, duration, and outcome of each
  self-validation test.
- **`TrxSerializer.Serialize`** — writes the results as a TRX file for a `.trx` results path.
- **`JUnitSerializer.Serialize`** — writes the results as JUnit XML for a `.xml` results path.

### Integration Pattern

`Validation` is the only unit that uses the package. It builds a `TestResults` collection while the self-validation
tests run, serializes it in the format selected by the extension of the results path, and writes the text to that
path. No TestResults type appears in any public signature. The package is referenced by a plain minimum version in the
project file; upgrading it requires re-running the tests and a review of this design.

The package serializes a collection that it is given; it does not choose the format and does not touch the file
system. Both are the job of `Validation`: a `.trx` path selects the TRX serializer and a `.xml` path selects the JUnit
serializer (the extension is compared without regard to case), and any other extension is reported as an error without
writing a file. A failure to create the folder or to write the file is reported by `Validation` as an error as well;
the serializers cannot raise it. Those behaviors belong to the Validation unit and are specified and verified there.

The serializers preserve the name, the outcome, and the duration of every test, which the verification tests of the
package assert by parsing the documents they write. The claim is limited to the outcomes that a self-validation run
produces, `Passed` and `Failed`, which round-trip unchanged in both formats. The other outcomes of the package are not
used by PrintMark and are not claimed: in the JUnit format the package writes a timed-out or aborted test as an error
element, and an inconclusive test as a passed one, so those outcomes do not read back unchanged. A failed test is
written as a failure element and never as an error element.
