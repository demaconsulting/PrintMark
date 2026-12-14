## TestResults Verification

This document provides the verification evidence for the TestResults runtime OTS software item. Requirements for this
OTS item are defined in the TestResults OTS Software Requirements document (`docs/reqstream/ots/test-results.yaml`).

### Required Functionality

TestResults (`PrintMark-OTS-TestResults-Trx` and `PrintMark-OTS-TestResults-JUnit`) shall serialize the self-validation
results of the tool to well-formed TRX and JUnit XML documents that keep the name, outcome, and duration of each test.

### Verification Approach

TestResults is a runtime library of the tool with no self-validation mode, so it is verified in two ways. The tests in
`test/OtsSoftwareTests/TestResultsTests.cs` use the real package directly, with a collection of passed and failed
results of known durations: they parse each serialized document as XML, assert the root element and the name, outcome,
and duration of every result, and read the document back with the deserializer of the package to prove that nothing was
lost. The tests of the tool (the project `DemaConsulting.PrintMark.Tool.Tests`) run the real self-validation and check
that the files written through the package exist and have the expected root element, in-process and through the built
tool. The package is not mocked.

### Test Environment

No setup beyond the standard test runner. The tests of the tool write the results files into scratch folders with
unique names in the temporary folder of the operating system and delete them afterwards; the package tests use only
in-memory strings.

### Acceptance Criteria

All scenarios below pass on every target framework. A document that is not well-formed XML, that lacks its root element
(`<TestRun` for TRX, `<testsuites` for JUnit), that loses or changes the name, outcome, or duration of a test, or a
results file that is not written by the tool is a failure.

### Test Scenarios

**TRX Results**: A collection of results serializes to a TRX test run whose `UnitTestResult` elements carry the test
names, the outcomes `Passed` and `Failed`, and the durations, and the deserializer returns the same values. A
self-validation run with a `.trx` results path writes a TRX test run. This scenario is tested by
`TestResults_Trx_Serialize_WritesWellFormedRunWithNamesOutcomesAndDurations`,
`Validation_Run_WithTrxResultsFile_WritesTrxFile`, and
`PrintMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**JUnit Results**: A collection of results serializes to a JUnit document whose test cases carry the test names and the
durations in seconds, with a failure element on the failed test only, and the deserializer returns the same names,
outcomes, and durations. A self-validation run with a `.xml` results path writes a JUnit document. This scenario is
tested by `TestResults_JUnit_Serialize_WritesWellFormedSuitesWithNamesOutcomesAndDurations`,
`Validation_Run_WithXmlResultsFile_WritesXmlFile`, and
`PrintMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.

The choice of the format by extension, the error for an unsupported extension, and the handling of write errors are
behaviors of the Validation unit, not of the package, and are verified by the tests of that unit.
