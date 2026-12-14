## xUnit Verification

This document provides the verification evidence for the xUnit OTS software item. Requirements
for this OTS item are defined in the xUnit OTS Software Requirements document.

### Required Functionality

xUnit v3 (xunit.v3 and xunit.runner.visualstudio) is the unit-testing framework used by the
project. It discovers and runs all test methods and writes TRX result files that feed into coverage
reporting and requirements traceability. Passing tests confirm the framework is functioning
correctly.

### Verification Approach

xUnit is verified by self-validation evidence from the CI pipeline. Each scenario names a specific
test method that xUnit must discover, execute, and record in a TRX result file. A passing pipeline
run for all scenarios constitutes evidence that both requirements are satisfied.

### Test Scenarios

#### MarkdownParser_Parse_AtxHeadings_ReturnsLevelsOneToSix

**Scenario**: xUnit discovers and runs this test; the test verifies that the Markdown parser turns
headings written with number signs into heading blocks of levels one to six.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PrintMark-OTS-xUnit-Execute`, `PrintMark-OTS-xUnit-Report`.

#### DocumentModel_Block_Attributes_DefaultIsEmpty

**Scenario**: xUnit discovers and runs this test; the test verifies that a document model block
starts with an empty attribute bag.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PrintMark-OTS-xUnit-Execute`, `PrintMark-OTS-xUnit-Report`.

#### PrintMarkLibrary_Diagnostics_Construction_ExposesAllFields

**Scenario**: xUnit discovers and runs this system-level test; the test verifies that a diagnostic
exposes the severity, code, message, source name, and line it was created with.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PrintMark-OTS-xUnit-Execute`, `PrintMark-OTS-xUnit-Report`.

### Requirements Coverage

- **`PrintMark-OTS-xUnit-Execute`**: MarkdownParser_Parse_AtxHeadings_ReturnsLevelsOneToSix,
  DocumentModel_Block_Attributes_DefaultIsEmpty,
  PrintMarkLibrary_Diagnostics_Construction_ExposesAllFields
- **`PrintMark-OTS-xUnit-Report`**: MarkdownParser_Parse_AtxHeadings_ReturnsLevelsOneToSix,
  DocumentModel_Block_Attributes_DefaultIsEmpty,
  PrintMarkLibrary_Diagnostics_Construction_ExposesAllFields
