## Utilities Verification

This document describes the subsystem-level verification strategy for the Utilities subsystem.

### Verification Approach

The `Utilities` subsystem is verified by integration tests defined in `UtilitiesSubsystemTests.cs`. Each test exercises
`PathHelpers` through realistic output-file workflows to confirm that the folder of an output file is created, that
the file can then be written, and that a folder that cannot be created is reported. `PathHelpers` has no dependencies
on other tool units, so no mocking is required.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All integration tests pass with zero failures.
- An output file can be written below a folder that did not exist once its folder has been created.
- `CreateParentDirectory` throws an `IOException` when a file stands where the folder must be, throws
  `ArgumentNullException` for a null path, and throws `ArgumentException` for an empty, blank, or malformed path.

### Test Scenarios

**UtilitiesSubsystem_OutputFileWorkflow_MissingFolder_CreatesFolderForFile**: An output file path below a folder that
does not exist is built, its folder is created with `PathHelpers.CreateParentDirectory`, and the file is written; the
file can be read back from the new folder. This scenario is tested by
`UtilitiesSubsystem_OutputFileWorkflow_MissingFolder_CreatesFolderForFile`.

**UtilitiesSubsystem_OutputFileWorkflow_FolderBlockedByFile_ThrowsIOException**: An output file path below an existing
file is passed to `PathHelpers.CreateParentDirectory`; an `IOException` is thrown so the caller can report it, and the
blocking file is unchanged. This scenario is tested by
`UtilitiesSubsystem_OutputFileWorkflow_FolderBlockedByFile_ThrowsIOException`.

**UtilitiesSubsystem_OutputFileWorkflow_InvalidPaths_ThrowsException**: A null path, an empty path, a blank path, and a
path with a NUL character are passed to `PathHelpers.CreateParentDirectory`; an `ArgumentNullException` is thrown for
the null path and an `ArgumentException` for each of the others. This scenario is tested by
`UtilitiesSubsystem_OutputFileWorkflow_InvalidPaths_ThrowsException`.
