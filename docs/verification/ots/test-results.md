## TestResults Verification

This document provides the verification evidence for the TestResults runtime OTS software item. Requirements for this
OTS item are defined in the TestResults OTS Software Requirements document (`docs/reqstream/ots/test-results.yaml`).

### Required Functionality

TestResults (`PrintMark-OTS-TestResults-Trx` and `PrintMark-OTS-TestResults-JUnit`) shall serialize the self-validation
results of the tool to TRX and JUnit XML files.

### Verification Approach

TestResults is a runtime library of the tool with no self-validation mode, so it is verified by integration test
evidence from the tests of the tool (the project `DemaConsulting.PrintMark.Tool.Tests`), not by
`test/OtsSoftwareTests/`, which holds the tests of the runtime OTS items of the library. The tests run the real
self-validation with the real package and check the files it writes, in-process and through the built tool. The package
is not mocked.

### Test Environment

No setup beyond the standard test runner. The tests write the results files into scratch folders with unique names in
the temporary folder of the operating system and delete them afterwards.

### Acceptance Criteria

All scenarios below pass on every target framework. A results file that is not written, that lacks its root element
(`<TestRun` for TRX, `<testsuites` for JUnit), or that is written for an unsupported extension is a failure.

### Test Scenarios

**TRX Results**: A self-validation run with a `.trx` results path writes a TRX test run. This scenario is tested by
`Validation_Run_WithTrxResultsFile_WritesTrxFile` and `PrintMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**JUnit Results**: A self-validation run with a `.xml` results path writes a JUnit document. This scenario is tested by
`Validation_Run_WithXmlResultsFile_WritesXmlFile` and
`PrintMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.
