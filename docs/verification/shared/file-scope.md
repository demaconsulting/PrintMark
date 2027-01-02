## FileScope Verification

This document provides the verification evidence for the FileScope Shared Package. Requirements for this Shared Package
are defined in the FileScope Shared Package Requirements document (`docs/reqstream/shared/file-scope.yaml`).

### Verification Approach

FileScope is verified by its own repository. Here, each advertised feature that PrintMark relies on is proven through
tests of this repository that use the real package, never a mock or test double. The tests are of two kinds:

- **Direct tests of the package** in `test/OtsSoftwareTests/FileScopeTests.cs`: each test works in a scratch folder
  and uses FileScope directly (not through the PrintMark library or tool) to show one feature: how a relative path is
  resolved, how a file is read (with and without exceptions), how an output and a log are replaced, how identity and
  real paths see through links, how the link modes decide, how a glob pattern lists files, how the existence check
  answers, how the exceptions derive from the base types, and how a scratch folder is cleaned up.
- **Tests of the features through PrintMark**: the library tests (`PrintMarkLibraryTests`, `PrintMarkCompilerTests`) and
  the tool tests (`ContextTests`, `CompileCommandTests`, `ValidationTests`, `CliSubsystemTests`, `ProgramTests`, and the
  system tests of `IntegrationTests`) prove the features as PrintMark uses them: the scope of the caller governing the
  files of the library, the file access options of the tool, the protections of the inputs, the log, and the results
  file.

The tests prove that PrintMark gets what it needs from the package; they do not re-verify the internals of the package.
The banned-API list of FileScope has no scenario of its own: the library and the tool build with it enabled, so a use of
a banned `System.IO` API is a build error (rule RS0030).

### Test Environment

No setup beyond the standard test runner. The tests need no network. A hard link needs no privilege and is created on
every machine; a junction needs none on Windows; a symbolic link needs a privilege on Windows (Developer Mode or an
administrator) and none elsewhere. A test that needs a kind of link that the machine cannot create is skipped with the
reason that FileScope reports, unless the environment variable `FILESCOPE_REQUIRE_LINKS=1` is set, as it is in the CI
test step on every operating system, where the test fails instead. The tests therefore run on every target framework and
every operating system, and the symbolic link evidence exists in a pipeline run.

### Acceptance Criteria

All scenarios below pass on every target framework. A file that is read as other text than written, an output that is
replaced in part, a link that is written through by a scope that does not allow it, a file outside the roots that a
contained scope reads or writes, a
link mode that decides differently from its definition, an input that an output, log, or results file replaces, or a
scratch folder that is left behind or that deletes through a link, is a failure.

### Test Scenarios

**Trusted Scope** (`PrintMark-Shared-FileScope-TrustedScope`): a trusted scope follows links, has no roots, and has the
working directory at its creation as its base folder; the tool uses it without file access options, and follows a link
to a folder. Tested by `FileScope_Resolve_RelativePath_UsesBaseFolderNotWorkingDirectory`,
`Context_Create_NoFileAccessOptions_ScopeIsTrustedOverWorkingDirectory`,
`CompileCommand_Run_FileAccessDefault_FollowsLinkedFolder`, and
`PrintMarkTool_FileAccessDefault_InputThroughLinkedFolder_WritesPdf`.

**Base Folder** (`PrintMark-Shared-FileScope-BaseFolder`): a relative path is resolved against the base folder of the
scope that was chosen, whatever the working directory is, by the library and by the tool. Tested by
`FileScope_Resolve_RelativePath_UsesBaseFolderNotWorkingDirectory`,
`PrintMarkLibrary_MarkdownSource_FromFile_RelativePath_IsResolvedAgainstTheScopeBase`, and
`Context_Create_FileAccessWithin_WithoutRoot_RootIsWorkingDirectory`.

**Other Volume** (`PrintMark-Shared-FileScope-OtherVolume`): on Windows, a rooted path of a file on another drive than
the base folder of the scope is opened through a contained scope that allows its folder and through a trusted scope, a
file of the same drive outside the roots is refused with `OutsideRoots`, and the resource has the anchored location
`X:/docs/build.log`, which `ContentLocation.Parse` refuses as rooted (`ContentLocation.TryParse` returns false). The
library and the tool render the include and the pictures of a document on another drive than their working folder.
The tests use a `subst` drive and skip, with the reason, where that is not available. Tested by
`FileScope_TryOpen_RootedPathOnAnotherVolume_OpensWithAnAnchoredLocation`,
`PrintMarkLibrary_CrossVolume_DocumentOnAnotherVolume_RendersIncludeAndImages`,
`PrintMarkLibrary_CrossVolume_ProjectOnAnotherVolume_RendersIncludeAndImages`,
`PrintMarkLibrary_CrossVolume_FromResource_AnchoredLocationNamesTheSourceAndRendersIncludeAndImages`, and
`PrintMarkTool_CrossVolume_DocumentOnAnotherDrive_RendersIncludeAndImage`.

**Link Policy** (`PrintMark-Shared-FileScope-LinkPolicy`): `follow` reads through any link, `within` follows a link
whose target is inside a root and refuses one that leaves it, `block` refuses every link, a path outside the roots is
refused for reading and writing, and the options of a scope are validated when it is created. The library and the tool
apply the choice of the caller or the user to every file: a link inside the root is followed or refused as the mode
says, a file of the content outside the roots is not read, and the options of the tool select the mode and the roots
of the content scope (the host inputs and outputs of the tool use a trusted scope). Tested by
`FileScope_LinkModes_FollowWithinBlock_DecideLinksAndRoots`,
`PrintMarkLibrary_MarkdownSource_FromFile_LinkPolicyOfScope_GovernsWhichFilesAreRead`,
`PrintMarkLibrary_Compile_FilePath_ScopeGovernsOutput_RefusesOutsideRootAndNeverWritesThroughLinks`,
`Context_Create_FileAccessFlag_SelectsLinkMode`, `Context_Create_AllowRootFlag_ImpliesWithinWithEveryRoot`,
`CompileCommand_Run_FileAccessBlock_InputThroughLinkedFolder_IsRefused`,
`CompileCommand_Run_FileAccessBlock_PlainFilesBelowRoot_Compile`,
`CompileCommand_Run_FileAccessWithin_LinkInsideRoot_IsFollowed`,
`CompileCommand_Run_FileAccessWithin_LinkLeadsOutsideRoot_IsRefused`,
`CompileCommand_Run_ProjectFileAccessWithin_InputOutsideRoot_IsRefused`,
`PrintMarkTool_FileAccessBlock_InputThroughLinkedFolder_ReportsErrorAndWritesNothing`, and
`PrintMarkTool_FileAccessWithin_LinkInsideAndOutsideRoot_FollowsOnlyInside`.

**Scope Options** (`PrintMark-Shared-FileScope-ScopeOptions`): a scope with roots in the follow mode, without a root in
the within or block mode, or with a root that is not an existing regular file or folder is refused when it is created,
with the faults `InvalidOption` and `NotFound`. Tested by
`FileScope_ScopeOptions_InvalidCombinations_AreRefusedWhenTheScopeIsCreated`.

**File Roots** (`PrintMark-Shared-FileScope-FileRoots`): a scope whose root is one file reads that file and refuses its
sibling and the path below it with `OutsideRoots`, refuses to write it with `Denied`, selects it for a literal pattern,
and refuses a file that replaced it. Tested by `FileScope_Contained_FileRoot_AllowsExactlyThatFileReadOnly`.

**Nested Roots** (`PrintMark-Shared-FileScope-NestedRoots`): a folder inside another root works in either order, and a
nested root reached through a link that leaves the outer root is refused when the scope is created with a
`PathAccessException`, `OutsideRoots` for `within` and `LinkRefused` for `block`, whose message names the root and the
link and tells to name the real path. Tested by
`FileScope_Contained_NestedRoot_IsPlacedByIdentityAndRefusedThroughALink`.

**Hard Link Policy** (`PrintMark-Shared-FileScope-HardLinkPolicy`): a file with a second hard link is refused by a
`within` and a `block` scope with the fault `HardLinkRefused`, is read when the options allow hard links, and is read by
a scope that follows links; a write at a hard-linked name is refused by the contained modes and leaves both names
unchanged. Tested by `FileScope_ContainedModes_FileWithSeveralHardLinks_IsRefusedUnlessAllowed` and
`FileScope_Write_HardLinkedName_ReplacedWhenFollowingAndRefusedWhenContained`.

**Name Validation** (`PrintMark-Shared-FileScope-NameValidation`): a name of more than 255 characters is refused with
`TooLong` by a scope that follows links and by a contained scope, a name of 255 characters is written, and a name with a
NUL character is refused with `InvalidName`. Tested by `FileScope_Scope_NameWithMoreThan255Units_IsRefusedAtEveryLevel`.

**Command Line Contract** (`PrintMark-Shared-FileScope-CommandLineContract`): the helper recognizes the two options,
takes the next argument as the value, refuses each legacy value (`any`, `roots`, `no-symlinks`, `roots,no-symlinks`, and
`no-symlinks,roots`) with its replacement and a root with `follow` in either
order, creates the content scope with the working folder and the folder of each source file as the default roots, names
the source file of a missing folder, and lets an explicit file root replace the defaults. Tested by
`FileScope_FileAccessCommandLine_OptionsMessagesHelpAndDefaultRoots_FollowTheContract`.

**Read File** (`PrintMark-Shared-FileScope-ReadFile`): a file is read whole as bytes or UTF-8 text with a byte order
mark honored, and a missing file is a `FileNotFoundException` that names the path. Tested by
`FileScope_ReadAllText_Utf8WithBomAndMissingFile_DecodesAndThrowsFileNotFound`,
`PrintMarkLibrary_MarkdownSource_FromFile_ReadsUtf8TextAndKeepsPath`,
`PrintMarkLibrary_MarkdownSource_FromFile_MissingFile_ThrowsFileNotFoundException`,
`PrintMarkCompiler_MarkdownSource_Construction_ValidatesAndComparesByValue`, and
`CompileCommand_Run_OneFile_WritesPdfAndReportsPageCount`.

**Atomic Write** (`PrintMark-Shared-FileScope-AtomicWrite`): a text content, a byte content, and a stream that a
callback fills each replace the content of an existing file in one step, and the folder holds only the output afterward;
the library writes compiled bytes this way, and the tool writes the PDF file and the results file. Tested by
`FileScope_Write_ExistingFile_ReplacesContentFromTextBytesAndStream` and
`CompileCommand_Run_ExistingOutput_ReplacedOnSuccess`.

**Atomic Write Folders** (`PrintMark-Shared-FileScope-AtomicWrite-Folders`): the missing folders of the destination are
created for the text, byte, and stream forms. Tested by
`FileScope_Write_MissingFolders_AreCreatedForTextBytesAndStream`,
`PrintMarkCompiler_Compile_FilePath_MissingFolder_CreatesFolders`,
`CompileCommand_Run_OutputFolderMissing_CreatesFolder`, `Validation_Run_WithResultsFileInMissingFolder_WritesFile`, and
`PrintMarkTool_OutputFiles_MissingFolder_CreatesFolders`.

**Atomic Write Links** (`PrintMark-Shared-FileScope-AtomicWrite-Links`): a hard link at the destination is replaced as a
name by a scope that follows links while the other name of the file keeps its content; the contained modes refuse a
hard-linked name, `block` refuses a symbolic link at the name, and `within` writes through a symbolic link to a target
under the roots, keeps the link, and refuses a target outside them. Tested by
`FileScope_WriteAndCreateOrReplace_HardLinkAtDestination_ReplacesLinkAndKeepsOtherName`,
`FileScope_Write_HardLinkedName_ReplacedWhenFollowingAndRefusedWhenContained`,
`FileScope_Write_SymbolicLinkedName_BlockRefusesAndWithinWritesThroughInsideTheRoots`, and
`CompileCommand_Run_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`.

**Atomic Write Failure** (`PrintMark-Shared-FileScope-AtomicWrite-Failure`): a failing write leaves the old content and
no temporary file. Tested by `FileScope_Write_ExistingFileMissingFolderAndFailure_ReplacesAtomicallyAndKeepsOldContent`,
`PrintMarkCompiler_Compile_FilePath_WritesOnlyAfterSuccess`,
`PrintMarkCompiler_Compile_FilePath_Success_LeavesOnlyTheDestinationFile`,
`PrintMarkCompiler_Compile_FilePath_FailedWrite_LeavesDestinationUntouchedAndNoTemporaryFile`,
`PrintMarkLibrary_Compile_FailingOutput_ReportsIoErrorAndKeepsExistingOutput`,
`CompileCommand_Run_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile`, and
`Validation_Run_WithResultsFolderBlockedByFile_ReportsError`.

**Staged Write** (`PrintMark-Shared-FileScope-CrashSafeLog`): an atomic write stream puts its content in a temporary
file beside the destination, named by the stable pattern of FileScope, with the missing folders of the destination
created; the destination is untouched until the stream is committed, disposing the stream without a commit removes the
temporary file and keeps the destination, committing replaces the destination in one step, a hard link at the
destination is replaced as a name while the other name of the file keeps its content, and a folder at the destination is
refused as not a regular file (a `PathAccessException` with the fault `NotRegularFile`). Flushed entries are readable
from a new handle while the stream is open or abandoned (the scenario does not kill a process; the claim is the
durability of a flushed write to an ordinary stream). Tested by
`FileScope_OpenWriteAtomic_TempIsRecognizableDiscardedOnDisposeAndFolderIsRefused`,
`FileScope_OpenWriteAtomic_CommitOverHardLink_ReplacesNameAndKeepsOtherName`,
`FileScope_CreateOrReplace_FlushedEntriesWithoutDispose_AreReadableFromANewHandle`,
`Context_Create_LogFlag_ExistingLog_StaysUntouchedUntilFinish`, `Context_Create_LogFlag_MissingFolder_CreatesLogFile`,
`Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent`,
`Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`, and
`Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException`.

**Real Path** (`PrintMark-Shared-FileScope-RealPath`): the real path of a file reached through a link to its folder is
the real path of the file, also for a name that does not exist yet, so the same file under two names is recognized.
Tested by `FileScope_IsSameFile_HardLinkAndLinkedFolder_RecognizedAndRealPathsResolved`,
`Context_IsSameFile_DifferentNamesOfOneFile_ReturnsTrue`, `Context_Create_LogFlag_SamePathAsMissingOutput_Throws`,
`Context_Create_LogFlag_IsInputFileThroughLinkedFolder_ThrowsAndKeepsInput`,
`CompileCommand_Run_OutputInLinkedFolderOfInput_ReportsError`, and
`CompileCommand_Run_OutputDiffersInCaseFromInput_RefusedOnlyOnCaseInsensitiveVolume`.

**File Identity** (`PrintMark-Shared-FileScope-FileIdentity`): two hard links of one file are the same file, two files
with equal content are not, and the real path of a resource that was read under one name of a hard linked file has the
file identity of the other name; the tool refuses an output, a log, or a results file that is a hard link to a file that
the run read. Tested by `FileScope_IsSameFile_HardLinkAndLinkedFolder_RecognizedAndRealPathsResolved`,
`FileScope_ResourceIdentity_HardLinkRead_HasTheFileIdOfTheOtherName`,
`Context_IsSameFile_DifferentNamesOfOneFile_ReturnsTrue`, `Context_IsSameFile_DifferentFiles_ReturnsFalse`,
`Context_Create_LogFlag_LogIsHardLinkToInput_ThrowsAndKeepsInput`,
`CompileCommand_Run_OutputIsHardLinkToInput_ReportsError`, and
`PrintMarkTool_OutputIsHardLinkToInput_Provided_ReportsErrorAndKeepsInput`.

**Existence Check** (`PrintMark-Shared-FileScope-ExistenceCheck`): the check answers for a file, a folder, and a missing
path, and answers a refused path with the decision (a fault and a message) instead of an exception. Tested by
`FileScope_TryFileExists_FileFolderMissingAndRefused_AnswersWithoutThrowing`,
`CompileCommand_Run_MissingInputFile_ReportsErrorAndWritesNothing`, and
`CompileCommand_Run_FileAccessBlock_InputThroughLinkedFolder_IsRefused`.

**Reads Without Exceptions** (`PrintMark-Shared-FileScope-TryRead`): the content of a file below the root is returned as
bytes and as text (a byte order mark honored), a path outside the root is answered with `false` and a decision with the
fault `OutsideRoots`, and a missing file is answered, for the bytes and for the text, with `false`, no content, and a
decision that is not allowed with the fault `NotFound` and a message. Tested by
`FileScope_TryReadAllBytesAndText_FileMissingAndRefused_ReturnContentOrDecision`,
`ProjectLoader_Load_WithinScope_RefusesFilesOutsideRoots`, `PrintMarkLibrary_CustomFont_OutsideScope_IsRefused`, and
`ImageLibrary_TryGetPicture_OutsideRoot_Refused`.

**Glob Matching** (`PrintMark-Shared-FileScope-Glob`): files that are created out of order are listed in a fixed order,
a double star reaches nested folders, a pattern that matches nothing gives an empty list, and a folder link that leaves
the roots of a contained scope is not entered, so the file behind it is not listed. Tested by
`FileScope_Glob_PatternsBelowTheBase_ListMatchesInAFixedOrderAndDoNotEnterEscapingLinks` and
`ProjectLoader_Load_MissingFiles_ReportsWarningForPatternAndErrorForLiteral`.

**Resolver Of Resources** (`PrintMark-Shared-FileScope-ResourceResolver`): a scope used as a resolver opens a reference
relative to the location of the file that names it (never the working directory), refuses what is never local (a remote
address, a network path) before any read, answers a missing file as a miss that a search continues past and a file
outside its roots as a refusal that stops it, and reads a whole resource within a limit. Tested by
`FileScope_ResourceResolver_Scope_OpensRelativeToTheReferrerAndRefusesWhatIsNeverLocal`,
`ImageLibrary_PictureSearch_RefusalStopsTheSearchAndGivesItsReason`, and
`ImageLibrary_PictureResolver_DecidesWhichFileAPictureMayLoad`.

**Layering Resolvers** (`PrintMark-Shared-FileScope-ResourceOverlay`): with files held in memory on top, a rooted path
and a path that leaves the folder fall through to the scope below (a trusted scope reads it, a scope that confines file
access refuses it), the files that memory holds are served from memory, and with the scope on top the refusal is final
and the memory layer is never asked. Tested by
`FileScope_MemoryResources_Overlay_RootedAndEscapingFallThroughOnlyFromMemoryOnTop`,
`ImageLibrary_Overlay_MemoryOnTop_AbsolutePathReachesTheLowerScope`, and
`ImageLibrary_Overlay_ScopeOnTop_RefusalIsFinalAndMemoryIsNeverAsked`.

**Resource Limits** (`PrintMark-Shared-FileScope-ResourceLimits`): a resource larger than the size limit is refused
before it is read, with the fault `TooLarge`; the resource that is over the limit on the number of distinct resources is
refused with the fault `TooMany`, while a repeat of a counted resource and a miss are not counted; a negative limit is
rejected. Tested by `FileScope_ResourceLimits_WithLimits_RefuseTooLargeAndTooManyResources`,
`ImageLibrary_ResourceLimits_PictureOverTheSizeLimit_IsRefusedAsTooLarge`, and
`ImageLibrary_ResourceLimits_TooManyPictures_TheNextOneIsRefused`.

**Files In Memory** (`PrintMark-Shared-FileScope-MemoryResources`): files held under logical paths are served through
the resolver interface relative to the referrer, and a library over them, and a whole compilation, ask for nothing else
and touch no file. Tested by `FileScope_MemoryResources_Overlay_RootedAndEscapingFallThroughOnlyFromMemoryOnTop`,
`ImageLibrary_InMemoryLibrary_DrawsEveryKindWithNoFile`, and
`PrintMarkCompiler_Compile_Resources_InMemory_AsksOnlyForTheFilesOfTheDocument`.

**Scratch Workspace** (`PrintMark-Shared-FileScope-ScratchWorkspace`): a scratch folder is unique, resolves names below
it, refuses a name or a link target that leaves it, and is deleted with everything in it, links included, without
affecting another folder; the self-tests of the tool use one each. Tested by
`FileScope_ScratchDirectory_DisposeWithLink_DeletesTreeAndLeavesOtherWorkspaces`,
`Validation_Run_CompileSampleTest_PassesAndIsReported`, and
`Validation_Run_DeterministicOutputTest_PassesAndIsReported`.

**Scratch Fixtures** (`PrintMark-Shared-FileScope-ScratchFixtures`): byte and text fixtures and folders are created
below the scratch folder with their missing folders, and the full path is returned. Tested by
`FileScope_ReadAllText_Utf8WithBomAndMissingFile_DecodesAndThrowsFileNotFound`,
`PrintMarkLibrary_MarkdownSource_FromFile_RelativePath_IsResolvedAgainstTheScopeBase`, and
`CompileCommand_Run_MissingInputFile_ReportsErrorAndWritesNothing`.

**Link Creation** (`PrintMark-Shared-FileScope-LinkCreation`): a hard link, a junction, and a symbolic link are created
in the scratch folder, a refusal of the machine to create a kind is answered with a reason, and a link name or target
that leaves the scratch folder throws a `PathException` with the fault `Escapes` before anything is created. Tested by
`FileScope_IsSameFile_HardLinkAndLinkedFolder_RecognizedAndRealPathsResolved`,
`FileScope_LinkModes_FollowWithinBlock_DecideLinksAndRoots`, and
`FileScope_ScratchDirectory_DisposeWithLink_DeletesTreeAndLeavesOtherWorkspaces`. The link scenarios of the library and
the tool (`Context_Create_LogFlag_LogIsSymbolicLinkToOutput_ThrowsAndKeepsOutput`,
`CompileCommand_Run_OutputIsLinkToInput_ReportsError`, `CompileCommand_Run_InputIsLinkToOutput_ReportsError`, and
`CompileCommand_Run_InputsThroughLinkedFolder_ReportsError`) create their links the same way.

**Required Links** (`PrintMark-Shared-FileScope-RequiredLinks`): with `FILESCOPE_REQUIRE_LINKS=1` a test that cannot
create a kind of link that the system can create fails instead of skipping. The evidence exists in the CI run, where the
variable is set; the symbolic link scenarios `CompileCommand_Run_OutputIsLinkToInput_ReportsError`,
`Context_Create_LogFlag_LogIsSymbolicLinkToOutput_ThrowsAndKeepsOutput`, and the folder link scenarios
`CompileCommand_Run_OutputInLinkedFolderOfInput_ReportsError` and
`FileScope_LinkModes_FollowWithinBlock_DecideLinksAndRoots` use the gate.

**Error Contract** (`PrintMark-Shared-FileScope-ErrorContract`): an invalid path is an `ArgumentException`, a refused
path an `UnauthorizedAccessException`, and a missing file a `FileNotFoundException`, which the tool reports as one
`Error:` line with exit code 1. Tested by `FileScope_Exceptions_InvalidRefusedAndMissing_DeriveFromTheBaseTypes`,
`Program_Main_LogPathWithNulCharacter_ReportsErrorAndReturnsOne`,
`Program_Main_ResultsPathWithNulCharacter_ReportsErrorAndReturnsOne`,
`Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne`, and
`Context_Create_AllowRootFlag_MissingFolder_ThrowsArgumentException`.
