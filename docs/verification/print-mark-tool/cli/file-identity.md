### FileIdentity Verification

This document describes the unit-level verification strategy for the `FileIdentity` unit.

#### Verification Approach

`FileIdentity` is verified with unit tests defined in `FileIdentityTests.cs`. The unit uses only .NET BCL file-system
types, so no mocking or test doubles are required: each test builds real files and folders in a scratch folder and
asks the unit about paths into it. The expected paths are built on the canonical path of the scratch folder, because
the temporary folder can itself lie below a link (for example `/var` on macOS). Symbolic links cannot be created
everywhere (Windows needs a privilege or developer mode), so the tests that need one create it through a helper that
skips the test, with a stated reason, when the file system or the user does not allow it. Those tests are
supplementary evidence: the requirements link only the tests that run on every platform, and CI runs the skipped tests
on the Linux and macOS runners, where links are allowed.

#### Test Environment

N/A - standard test environment. The tests use a scratch folder with a unique name in the temporary folder of the
operating system and delete it afterwards.

#### Acceptance Criteria

- All unit tests pass with zero failures (the symbolic-link tests are skipped where links are not allowed).
- The canonical path of a path with `.` and `..` segments is the normalized full path; the part that does not exist is
  appended as typed.
- A link to a file, a link on a folder of the path, and a link whose target lies below another link are each replaced
  by the final target; a loop of links ends without an exception.
- Two paths are the same file when their canonical paths are equal, whether or not the file exists, so a file reached
  through a real folder and through a link to that folder is one file; two different files are not.
- Two paths that differ only in letter case are the same file exactly when the volume treats them as one file.
- A null path is rejected with `ArgumentNullException` and an empty path with `ArgumentException`.

#### Test Scenarios

**FileIdentity_GetCanonicalPath_DotSegments_ReturnsNormalizedFullPath**: An existing file is named through a `.` and a
`..` segment; the canonical path is the normalized, fully qualified path of the file. This scenario is tested by
`FileIdentity_GetCanonicalPath_DotSegments_ReturnsNormalizedFullPath`.

**FileIdentity_GetCanonicalPath_MissingFolderAndFile_AppendsTypedNames**: A path whose last two folders and file do not
exist is canonicalized; the existing part is canonical and the rest is appended as typed, so the name of an output file
that has not been written yet can be compared. This scenario is tested by
`FileIdentity_GetCanonicalPath_MissingFolderAndFile_AppendsTypedNames`.

**FileIdentity_GetCanonicalPath_LinkToFile_ReturnsTargetPath**: A symbolic link to a file is canonicalized; the result
is the canonical path of the target. Skipped where symbolic links are not allowed. This scenario is tested by
`FileIdentity_GetCanonicalPath_LinkToFile_ReturnsTargetPath`.

**FileIdentity_GetCanonicalPath_LinkedParentFolder_ReturnsRealPath**: A file below a symbolic link to a folder, and a
file name that does not exist below it, are canonicalized; both results are below the real folder, confirming that a
link on a folder of the path, and not only on the file name, is resolved. Skipped where symbolic links are not allowed.
This scenario is tested by `FileIdentity_GetCanonicalPath_LinkedParentFolder_ReturnsRealPath`.

**FileIdentity_GetCanonicalPath_TargetBelowLink_ReturnsRealPath**: A link points into a folder through another link; a
file below the second link is canonicalized and both links are resolved. Skipped where symbolic links are not allowed.
This scenario is tested by `FileIdentity_GetCanonicalPath_TargetBelowLink_ReturnsRealPath`.

**FileIdentity_GetCanonicalPath_LinkLoop_ReturnsWithoutThrowing**: Two links point at each other; canonicalizing one
returns a full path without throwing or hanging. Skipped where symbolic links are not allowed. This scenario is tested
by `FileIdentity_GetCanonicalPath_LinkLoop_ReturnsWithoutThrowing`.

**FileIdentity_GetCanonicalPath_NullOrEmptyPath_Throws**: A null path throws `ArgumentNullException` and an empty path
throws `ArgumentException`. This scenario is tested by `FileIdentity_GetCanonicalPath_NullOrEmptyPath_Throws`.

**FileIdentity_IsSameFile_SameFileTypedTwoWays_ReturnsTrue**: A path and its dotted form are compared, for a file that
exists and for one that does not; both are the same file. This scenario is tested by
`FileIdentity_IsSameFile_SameFileTypedTwoWays_ReturnsTrue`.

**FileIdentity_IsSameFile_DifferentFiles_ReturnsFalse**: Two files with the same content, and an existing file and a
name that does not exist, are compared; none is the same file. This scenario is tested by
`FileIdentity_IsSameFile_DifferentFiles_ReturnsFalse`.

**FileIdentity_IsSameFile_LinkToFile_ReturnsTrue**: A file and a symbolic link to it are compared in both orders; they
are the same file. Skipped where symbolic links are not allowed. This scenario is tested by
`FileIdentity_IsSameFile_LinkToFile_ReturnsTrue`.

**FileIdentity_IsSameFile_RealAndLinkedParentFolder_ReturnsTrue**: A file is named through its real folder and through a
symbolic link to that folder, in both orders, and a name that does not exist is named through each; each pair is the
same file, and the existing file and the missing name are not. Skipped where symbolic links are not allowed. This
scenario is tested by `FileIdentity_IsSameFile_RealAndLinkedParentFolder_ReturnsTrue`.

**FileIdentity_IsSameFile_NamesDifferInCase_SameOnlyOnCaseInsensitiveVolume**: A file and its name in capital letters
are compared. The test asks the volume whether the capital name exists; the answer of the unit equals that: the same
file on a volume that ignores case (Windows and default macOS volumes), another file on a case-sensitive one (Linux).
This scenario is tested by `FileIdentity_IsSameFile_NamesDifferInCase_SameOnlyOnCaseInsensitiveVolume`.

**FileIdentity_IsSameFile_NullOrEmptyPath_Throws**: A null path in either position throws `ArgumentNullException` and
an empty path in either position throws `ArgumentException`. This scenario is tested by
`FileIdentity_IsSameFile_NullOrEmptyPath_Throws`.
