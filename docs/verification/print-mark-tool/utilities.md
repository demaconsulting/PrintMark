## Utilities Verification

This document describes the subsystem-level verification strategy for the Utilities subsystem.

### Verification Approach

The `Utilities` subsystem is verified by integration tests defined in `UtilitiesSubsystemTests.cs`. Each test exercises
`PathHelpers` through realistic path-combination workflows to confirm that valid paths are resolved correctly, traversal
attacks are rejected, and the resulting paths can be used for actual directory creation. `PathHelpers` has no
dependencies on other tool units, so no mocking is required.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All integration tests pass with zero failures.
- Valid relative paths are combined correctly with no exception, and the returned path contains the requested relative
  components, below the base directory.
- A `..` segment that resolves back inside the base directory is accepted and the components are returned as supplied.
- Path traversal patterns (e.g., `../`) that resolve outside the base directory cause `ArgumentException` to be thrown.
- Absolute paths supplied as the relative argument cause `ArgumentException` to be thrown.
- Null inputs to `SafePathCombine` cause `ArgumentNullException`.
- Paths produced by `SafePathCombine` can be passed directly to `Directory.CreateDirectory`.
- An output file can be written below a folder that did not exist once its folder has been created.
- `CreateParentDirectory` throws an `IOException` when a file stands where the folder must be, throws
  `ArgumentNullException` for a null path, and throws `ArgumentException` for an empty, blank, or malformed path.

### Test Scenarios

**UtilitiesSubsystem_PathResolutionWorkflow_ValidPaths_ResolvesCorrectly**: Multiple valid relative path arguments are
combined with a base path using `PathHelpers.SafePathCombine`; each result equals the join of the base and the relative
path, so the requested components are present, and remains within the base directory; no exception is thrown. This
scenario is tested by `UtilitiesSubsystem_PathResolutionWorkflow_ValidPaths_ResolvesCorrectly`.

**UtilitiesSubsystem_PathResolutionWorkflow_DoubleDotsStayingInBase_KeepsComponents**: Relative paths whose `..`
segments resolve back inside the base directory (`sub/../file.txt`, `a/b/../../file.txt`) and a name that only begins
with dots (`..data/file.txt`) are combined; each is accepted and returned exactly as joined, and resolves below the
base. This scenario is tested by `UtilitiesSubsystem_PathResolutionWorkflow_DoubleDotsStayingInBase_KeepsComponents`.

**UtilitiesSubsystem_PathResolutionWorkflow_NullInputs_ThrowsArgumentNullException**: A null base path and a null
relative path are passed to `SafePathCombine`; an `ArgumentNullException` is thrown for each. This scenario is tested by
`UtilitiesSubsystem_PathResolutionWorkflow_NullInputs_ThrowsArgumentNullException`.

**UtilitiesSubsystem_PathTraversalValidation_DangerousPaths_ThrowsException**: Multiple path traversal patterns (e.g.,
`../`, `subfolder/../../../`) are passed to `SafePathCombine`; an `ArgumentException` is thrown for each traversal
pattern and no traversal succeeds. This scenario is tested by
`UtilitiesSubsystem_PathTraversalValidation_DangerousPaths_ThrowsException`.

**UtilitiesSubsystem_AbsolutePathRejection_ThrowsException**: Absolute paths (e.g., `/etc/passwd` and on Windows
`C:\Windows\System32\file.txt`) are passed as the relative path argument to `SafePathCombine`; an `ArgumentException` is
thrown for each and no injection succeeds. This scenario is tested by
`UtilitiesSubsystem_AbsolutePathRejection_ThrowsException`.

**UtilitiesSubsystem_DirectoryCreationWorkflow_ValidPaths_CreatesDirectories**: `PathHelpers.SafePathCombine` is used to
compute a nested path, and the resulting path is passed to `Directory.CreateDirectory`; the directory is created at the
expected location within the base directory. This scenario is tested by
`UtilitiesSubsystem_DirectoryCreationWorkflow_ValidPaths_CreatesDirectories`.

**UtilitiesSubsystem_OutputFileWorkflow_MissingFolder_CreatesFolderForFile**: An output file path below a folder that
does not exist is built with `SafePathCombine`, its folder is created with `PathHelpers.CreateParentDirectory`, and the
file is written; the file can be read back from the new folder. This scenario is tested by
`UtilitiesSubsystem_OutputFileWorkflow_MissingFolder_CreatesFolderForFile`.

**UtilitiesSubsystem_OutputFileWorkflow_FolderBlockedByFile_ThrowsIOException**: An output file path below an existing
file is passed to `PathHelpers.CreateParentDirectory`; an `IOException` is thrown so the caller can report it, and the
blocking file is unchanged. This scenario is tested by
`UtilitiesSubsystem_OutputFileWorkflow_FolderBlockedByFile_ThrowsIOException`.

**UtilitiesSubsystem_OutputFileWorkflow_InvalidPaths_ThrowsException**: A null path, an empty path, a blank path, and a
path with a NUL character are passed to `PathHelpers.CreateParentDirectory`; an `ArgumentNullException` is thrown for
the null path and an `ArgumentException` for each of the others. This scenario is tested by
`UtilitiesSubsystem_OutputFileWorkflow_InvalidPaths_ThrowsException`.
