### PathHelpers Verification

This document describes the unit-level verification strategy for the `PathHelpers` unit.

#### Verification Approach

`PathHelpers` is verified with unit tests defined in `PathHelpersTests.cs`. `CreateParentDirectory` is tested against
real folders below the system temporary folder, which each test creates with a unique name and deletes afterward. The
unit uses only .NET BCL types, so no mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `CreateParentDirectory` creates every missing folder of an output file path, keeps an existing
  folder's contents, throws an `IOException` when a file has the folder's name, throws
  `ArgumentNullException` for a null path, and throws `ArgumentException` for an empty, blank, or malformed
  (NUL character) path.

#### Test Scenarios

**PathHelpers_CreateParentDirectory_MissingFolder_CreatesFolder**: The path of a file two folder
levels below a folder that does not exist is passed; both folders are created and the file itself
is not. This scenario is tested by `PathHelpers_CreateParentDirectory_MissingFolder_CreatesFolder`.

**PathHelpers_CreateParentDirectory_ExistingFolder_KeepsContents**: The path of a new file in an
existing folder that already holds a file is passed; no exception is thrown and the existing file
is unchanged. This scenario is tested by
`PathHelpers_CreateParentDirectory_ExistingFolder_KeepsContents`.

**PathHelpers_CreateParentDirectory_FolderIsFile_ThrowsIOException**: The path of a file whose
folder name is taken by an existing file is passed; an `IOException` is thrown, so the caller can
report the failure. This scenario is tested by
`PathHelpers_CreateParentDirectory_FolderIsFile_ThrowsIOException`.

**PathHelpers_CreateParentDirectory_NullPath_ThrowsArgumentNullException**: `null` is passed as
the file path; an `ArgumentNullException` is thrown. This scenario is tested by
`PathHelpers_CreateParentDirectory_NullPath_ThrowsArgumentNullException`.

**PathHelpers_CreateParentDirectory_EmptyPath_ThrowsArgumentException**: An empty string and a
blank string are passed as the file path; an `ArgumentException` is thrown for each. This
scenario is tested by `PathHelpers_CreateParentDirectory_EmptyPath_ThrowsArgumentException`.

**PathHelpers_CreateParentDirectory_InvalidCharacter_ThrowsArgumentException**: A file path that contains a NUL
character is passed; an `ArgumentException` is thrown, so the caller can report the malformed path. This scenario is
tested by `PathHelpers_CreateParentDirectory_InvalidCharacter_ThrowsArgumentException`.
