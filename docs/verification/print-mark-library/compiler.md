## Compiler Verification

This document describes the unit-level verification strategy for the `Compiler` unit.

### Verification Approach

The unit is verified by unit tests in `PrintMarkCompilerTests.cs`, `PrintMarkCompilerThemeTests.cs` (the theme input),
`PrintMarkCompilerProjectTests.cs`, `PrintMarkCompilerFileAccessTests.cs` (the files that a picture names, with real
files of unique content in a folder outside the folder of the scope), `PrintMarkCompilerVectorScopeTests.cs` (whether a
diagram is a vector drawing or pixels for each kind of scope, by every way that compiles), and
`PrintMarkCompilerResourcesTests.cs` (the content resolver of the options, through every way of giving the compiler its
files: none, a trusted scope, a scope that confines file access with each link mode, files held in memory, memory over a
scope, and memory alone through the overload that returns bytes; the resolver doubles of `Layout/ResolverDoubles.cs` and
a recording resolver prove which files were asked for), `PrintMarkCompilerFormatTests.cs` (every kind of picture that
CanvasNet draws), and `PrintMarkCompilerPictureOptionsTests.cs` (the options of a picture, through every way of giving
the compiler its files, in PDF/A, and in a strict project), `PrintMarkCompilerMathTests.cs` (TeX math: the
structure, the text, and the replacement text of the equations, PDF/A and accessibility, the report of an equation that
cannot be drawn, strict mode, and the switch that turns math off), and `PrintMarkCompilerMathContextTests.cs` (TeX math
in every place that lays text out, and the plain places) that use the public API (`PrintMarkCompiler`,
`CompileOptions`, `CompileResult`, `MarkdownSource`, `ThemeSource`, `Diagnostic`, `PrintMarkProject`,
`ProjectOverrides`) and the internal accessibility and PDF/A checks, and read the compiled PDF files back with PdfKit
(page count, title, language, dates, media box, text, structure, links, the PDF/A identification, and the embedded
files). `ApiExampleTests.cs` compiles every C# example of the API reference with Roslyn
(`Microsoft.CodeAnalysis.CSharp`, a test-only package): the XML documentation file that the build copies next to the
tests, and the project file of the library, which the test project copies as a `Content` link, as the source of the
library description. The stages behind the compiler (parser, theme, layout, renderer) are documented dependencies and
are used for real; nothing is mocked. Tests that need a project write its files to a scratch folder and load it through
a real trusted scope. Tests that touch the file system work in a scratch folder of the Shared Package FileScope
(`ScratchDirectory`), whose scope is the one that the tests hand to the library, and delete what they create. Failures
of the destination are provoked with real conditions, not mocks: a destination that is an existing folder, and a stream
whose write throws.

The cancellation and the progress of the compiler are verified at unit level by `PrintMarkCompilerCancellationTests.cs`
(the six overloads of `Compile` with the real stages and the real CanvasNet, and the entry check of the shared pipeline)
and `CompileControlTests.cs` (the carrier of the token and the sink), with the helpers of `CancellationTestSupport.cs`;
the same behavior through the public API is verified at system level by `PrintMarkLibraryCancellationTests.cs`, which is
a review artifact of the system and is not evidence of this unit. Every trigger is deterministic and uses no timer: a
token that is cancelled before the call; a progress callback that cancels the token at a chosen report (the compiler
reports on its own thread, so the cancel happens at a known point, and the check after the report makes it take effect
at the next boundary); a content resolver that cancels the token when a chosen file is opened (the data file of a chart,
a picture, the image of a theme); and, for the checks that no report precedes or repeats, an internal seam of the
`CompileControl` (see below). The progress callbacks of the tests are classes that implement
`IProgress<CompileProgress>` and do their work in `Report` (`RecordingProgress`), because that is what makes the cancel
land at the boundary of the report: a `Progress<T>` posts its handler to the context that it captured, so the handler of
one runs later and the cancellation is seen at a later boundary, which the documentation states and the tests do not
depend on. A test that cancels proves "writes nothing" with the real file system of a scratch folder
(`ScratchDirectory`): the destination does not exist, or exists with its old content, and the output folder holds no
other entry (so no temporary file), and a stream has length 0.

The seam for the checks that nothing else repeats is `CompileControl.Checkpoint` (an internal `Action<string>?` that is
`null` in every real compilation): the check at the entry of the pipeline, the check before the parse of each source,
the checks of the loader before each part and before each file, and the check before the file is saved each call it with
their name (`CompileControl.Checkpoints`) immediately before they look at the token, at the cost of one null check. A
test passes a token that is live when the call starts and cancels it from the seam when, and only when, the named
checkpoint is reached, and then asserts that the call throws and that the log of the checkpoints that were reached (or
the next report, or the next file that was read) stops there, so that no later check that repeats the one under test can
be what stopped the work. The seam is reached through the `InternalsVisibleTo` of the tests, adds no public API, and
keeps no state.

### Test Environment

No setup beyond the standard test runner. The tests need no network and no installed fonts.

### Acceptance Criteria

All scenarios below pass on every target framework. Misuse that is not rejected with the documented exception, output
that differs between two runs on the same runtime, a date in the file that nobody asked for (the only date without a
request is the fixed 1970-01-01 of PDF/A and attachments, reported as `PM0033`; a value of the clock is always a
failure), a file that is replaced or damaged after a failed compilation or write, a temporary file left behind, a closed
stream, a project with errors that compiles, an option that does not win over the project, a link problem that is not an
error in a strict project, a PDF/A claim or an attachment that is missing or wrong, a file that a picture names that is
read or drawn, a compilation of a loaded project that gives other bytes or diagnostics when it runs beside others, or a
diagnostic out of the order of the stages is a failure. A cancelled compilation that returns bytes, writes a byte to a
stream, creates or changes a file or a temporary file, or reports a diagnostic instead of throwing an
`OperationCanceledException`, a progress report that is out of the order of the phases, one that starts a part, a page,
or a picture after the report that cancelled (for a synchronous callback; a `Progress<T>` runs its handler later, so the
cancellation is seen at a later boundary and a cancellation after the `Writing` report may be too late, which the
documentation states), and a progress callback or token that changes the bytes are failures. A checkpoint that can be
removed without a named test failing is a failure of the verification.

### Test Scenarios

#### Pipeline and outputs

- `PrintMarkCompiler_Compile_Sources_RunsPipelineAndReportsPageCount`: a document with a table and many paragraphs gives
  a file whose page count equals the page count of the result, with the parser warning first.
- `PrintMarkCompiler_Compile_LayoutOptions_ChangeTheOutput`: paper size, justification, and heading numbers each change
  the output, and A4 gives the A4 media box.
- `PrintMarkCompiler_Compile_Stream_WritesFileAndLeavesStreamOpen`: the stream overload writes the same bytes as the
  byte array overload and leaves the stream open.
- `PrintMarkCompiler_Compile_FailingStream_ThrowsIoExceptionAndLeavesStreamOpen`: a stream whose write fails surfaces
  its own `IOException` and is not closed.
- `PrintMarkCompiler_Compile_Stream_FailedCompilation_WritesNothingToTheStream`: a compilation that throws (two sources
  with one name) leaves a writable stream empty, open, and still writable.
- `PrintMarkCompiler_Compile_FilePath_WritesOnlyAfterSuccess`: a failed call (duplicate names) leaves an existing file
  untouched and a successful call replaces it with a PDF file.
- `PrintMarkCompiler_Compile_FilePath_Success_LeavesOnlyTheDestinationFile`: after a successful write the folder holds
  only the destination, which equals the byte array overload (the temporary file is gone).
- `PrintMarkCompiler_Compile_FilePath_FailedWrite_LeavesDestinationUntouchedAndNoTemporaryFile`: the destination is an
  existing folder, which cannot be replaced by a file; the `IOException` or `UnauthorizedAccessException` reaches the
  caller, the folder and its content are intact, and no temporary file is left in the parent folder.
- `PrintMarkCompiler_Compile_FilePath_MissingFolder_CreatesFolders`: the scope creates the missing folders of the
  output path and the file is written below them.
- `PrintMarkCompiler_Compile_FilePath_DestinationIsLink_ReplacesTheLinkAndLeavesItsTarget`: a hard link at the output
  path is replaced by the PDF file and the file that shared its content keeps its content (skipped where the machine
  cannot create hard links).
- `PrintMarkCompiler_Compile_MissingOutput_ThrowsArgumentExceptionsAndWritesNothing`: a null stream, a null path, an
  empty path, a white-space path, and a read-only stream are rejected with the documented exception types naming
  `output` or `outputPath`, and the read-only stream is untouched.
- `PrintMarkCompiler_Compile_ToAFileThatTheProjectReads_ThrowsAndKeepsTheFile`: a project written to its own project
  file, a metadata file, or an input file (spelled with dot segments) throws an `ArgumentException` that names the file,
  and every file keeps its content.
- `PrintMarkCompiler_Compile_SourcesToTheFileOfASource_ThrowsAndKeepsTheFile`: sources written to the path of a source
  file throw and keep that file, while a source made from text that names no file does not block its path.
- `PrintMarkCompiler_Compile_ReadLog_EveryKindOfFileTheProjectReads_IsRecorded` (`PrintMark-Compiler-ReadLog`): for a
  project that reads each kind of file (the project, the project that a defaults file imports, a theme, a file that a
  theme extends, a metadata file, an attachment, an include, a picture, diagram data, a theme font, a Markdown file),
  the log of the overrides and the options contains that file after the load and the compilation, and does not contain a
  file that nothing read.
- `PrintMarkCompiler_Compile_ReadLog_PlainSourcesRecordWhatTheyRead`: a plain compilation records the include, the
  picture, the diagram data, and the theme font that it reads in the log of its options.
- `PrintMarkCompiler_Compile_ProjectToAFileTheProjectRead_ThrowsAndKeepsTheFile`: a project loaded without a log of the
  caller, compiled to the path of each kind of file that it read, throws an `ArgumentException` that names the file and
  keeps its bytes; `PrintMarkCompiler_Compile_ProjectToAHardLinkOfAnIncludedFile_ThrowsAndKeepsBothNames`: a hard link
  of an included file is refused too, and both names keep their content.
- `PrintMarkCompiler_Compile_SourcesToAFileTheCompilationRead_ThrowsAndKeepsTheFile`: sources compiled to the path of an
  include, a picture, diagram data, or the source file itself throw and keep the file.
- `PrintMarkCompiler_Compile_ReadLog_ProjectWithoutALogOfTheCaller_StillRefusesAReadFile`: a project that kept a log of
  its own, compiled with a compiler that has none, still refuses a read file.
- `PrintMarkCompiler_Compile_SourcesWithAThemeFromFile_ToTheThemeFile_ThrowsAndKeepsTheFile`,
  `PrintMarkCompiler_Compile_ProjectWithAThemeFromFileOverride_ToTheThemeFile_ThrowsAndKeepsTheFile`, and
  `PrintMarkCompiler_Compile_ReadLog_ThemeFromFile_IsRecordedInTheLogOfTheCaller` (`PrintMark-Compiler-ReadLog`): a
  theme that `ThemeSource.FromFile` read, handed to the options or to the overrides of a project, is a read file: the
  file overloads refuse its path and keep its bytes, and the log of the caller contains it.
- `PrintMarkCompiler_Compile_ThemeFromHostFile_ToTheThemeFile_ThrowsAndKeepsTheFile`: the same for a theme of
  `ThemeSource.FromHostFile`, in the options and in the overrides.
- `PrintMarkCompiler_Compile_MarkdownFromFileOfAnotherScope_ToTheMarkdownFile_ThrowsAndKeepsTheFile` and
  `PrintMarkCompiler_Compile_MarkdownFromResourceOfAnotherScope_ToTheMarkdownFile_ThrowsAndKeepsTheFile`: a source that
  `MarkdownSource.FromFile` or `FromResource` read through one scope is refused as the output of a compilation that
  writes through another scope (named by its full path), while Markdown held in memory names no file;
  `PrintMarkCompiler_Compile_ReadLog_MarkdownFromFileWithoutAFileOutput_IsRecorded`: a compilation that writes no file
  records the file of the source in the log of its options.
- `PrintMarkCompiler_Compile_ThemeSourceWithItsOwnResources_ToTheFontFile_ThrowsAndKeepsTheFile`: a font that a theme
  source reads through a resolver of its own is refused as the output of a compilation that writes through another
  scope.
- `FileReadLog_Add_ExistingFileAndItsHardLink_ContainsBoth`, `FileReadLog_AddAndContains_MissingFile_ContainsNothing`,
  `FileReadLog_Contains_PathOutsideTheRoots_IsFalse`, and
  `FileReadLog_Watch_OpenedFiles_AreRecordedAndMemoryAndRefusalsAreNot`: the log recognizes a file, its hard link, and
  its spelling through dot segments; a path that does not exist, or that the scope refuses, is not contained and does
  not throw; a file that a watched resolver opened (and a hard link of it) is contained, and a file of memory, a refused
  resolution, and an unrelated file are not.

#### Sources and options

- `PrintMarkCompiler_Compile_InvalidSources_ThrowArgumentExceptions`: null, empty, a null entry, and repeated names (the
  message names the repeated name), and a null stream.
- `PrintMarkCompiler_MarkdownSource_WhiteSpaceName_IsRejected`: a name that is white space is rejected by the
  constructor, as it would be the empty source of a diagnostic.
- `PrintMarkCompiler_MarkdownSource_Construction_ValidatesAndComparesByValue`: argument validation, value equality, and
  a byte order mark that is honored when reading a file through a scope; a null scope, a null path, and an empty path
  are rejected.
- `MarkdownSource_FromFile_RelativePath_IsResolvedAgainstTheScopeBase`: a relative path is read against the base folder
  of the scope (not the working folder) and the name of the source stays the path as supplied.
- `MarkdownSource_FromFile_RootsOfScope_GovernWhichFilesAreRead`: a file outside the roots of the scope is refused with
  an `UnauthorizedAccessException` and a file inside is read.
- `PrintMarkLibrary_CrossVolume_DocumentOnAnotherVolume_RendersIncludeAndImages`,
  `_ProjectOnAnotherVolume_RendersIncludeAndImages`, and
  `_FromResource_AnchoredLocationNamesTheSourceAndRendersIncludeAndImages`
  (`PrintMark-Compiler-FileScopeOtherVolume`): see *Other volume* below.
- `MarkdownSource_FromFile_WhiteSpacePath_IsRejectedBeforeReading`: a path that is white space is rejected with an
  `ArgumentException` that names `path` (not an error of the scope), before the scope reads anything.
- `MarkdownSource_FromFile_MissingMalformedOrNullArguments_ThrowStandardExceptions`: a missing file is a
  `FileNotFoundException`, a malformed path an `ArgumentException`, and a null scope an `ArgumentNullException`.
- `PrintMarkCompiler_Compile_FilePath_ScopeGovernsOutput_RefusesOutsideRootAndWritesBelowBase`: a path outside the roots
  of the scope is refused and nothing is created there, a relative path is written below the base folder, and a null
  scope is rejected.
- `PrintMarkCompiler_CompileOptions_Defaults_AreDocumented`: every default (the options that follow the theme or the
  project are null).
- `PrintMarkCompiler_Constructor_InvalidOptions_ThrowsArgumentException`: empty title, bad language tags, a null
  keyword, and an undefined paper size are rejected, naming the options parameter.
- `PrintMarkCompiler_Constructor_UndefinedPdfALevel_ThrowsArgumentOutOfRangeException`: a PDF/A level that is not a
  defined value is rejected, naming the options parameter.
- `PrintMarkCompiler_Constructor_LinkBaseUrlNotWebAddress_ThrowsArgumentException` and
  `PrintMarkCompiler_Constructor_LinkBaseUrlWebAddress_IsAccepted`: a link base that is not an absolute http or https
  address is rejected, naming the options parameter, and a web address is accepted.
- `PrintMarkCompiler_Constructor_ValidOptions_AreAccepted`: no options, and a range of language tags, including one with
  surrounding spaces, which the file records trimmed.
- `PrintMarkCompiler_CompileOptions_Keywords_AreCopiedWhenSet`: the options keep their own copy of the keyword list, and
  a null list is rejected.
- `PrintMarkCompiler_Constructor_Keywords_AreCopied`: changing the list afterwards does not change the output.
- `PrintMarkCompiler_Compile_CompressStreamsOff_GivesLargerFileWithSameContent`: a larger file with the same text.
- `PrintMarkCompiler_Compile_Title_IsChosenInDocumentedOrder`: option, first level-1 heading (white space folded,
  formatting dropped), name of the first source without folder and extension, then `Untitled`.
- `PrintMarkCompiler_ThemeSource_WhiteSpaceName_IsRejected`: a name that is white space is rejected by the
  constructor and by `FromStream`, as it would be the empty source of a diagnostic.
- `PrintMarkCompiler_ThemeSource_Construction_ValidatesAndComparesByValue`: null and empty names, a null text, and a
  null base folder are rejected; empty text is accepted; value equality includes the base folder, also through a `with`
  expression.
- `PrintMarkCompiler_ThemeSource_FromStream_ReadsUtf8AndLeavesStreamOpen`: a byte order mark is honored and not part of
  the text, the stream stays open and is at its end; a null stream, a write-only stream (naming `stream`), and a null or
  empty name are rejected, and the `IOException` of a failing stream reaches the caller unchanged.
- `PrintMarkCompiler_ThemeSource_FromFile_WhiteSpacePath_IsRejectedBeforeReading`: a path that is white space is
  rejected with an `ArgumentException` that names `path` (not an error of the scope), before the scope reads anything.
- `PrintMarkCompiler_ThemeSource_FromFile_ReadsThroughScopeAndSetsBaseFolder`: the name is the path as given, the text
  is the file, the base folder is the folder of the file (empty for a file in the base folder of the scope); a path
  outside the roots is refused, a missing file is a `FileNotFoundException`, a path with an invalid character (a NUL) is
  an `ArgumentException` (a `PathException` of the file scope, as for a Markdown file), and null and empty
  arguments are rejected.
- `PrintMarkCompiler_ThemeSource_FromHostFile_ReadsThroughTheHostScopeAndReportsFileProblemsWhenApplied`
  (`PrintMark-Compiler-ThemeSourceHost` and `-ThemeSourceHostProblems`): the name is the path, the text the file, the
  base folder the folder of the file, and the source has no resolver of its own; a file that is missing and a file that
  a narrow host scope refuses make a source without an exception, and each compiles to a document with a PM0012 error
  that names the theme; a null scope, a null path, and a blank path are rejected.
- `PrintMarkCompiler_Compile_HostThemeSource_FontAndImageBesideTheTheme_AreReadWhileTheContentScopeIsConfined`
  (`PrintMark-Compiler-ThemeSourceHostAssets`): with a content scope confined to `docs` and a theme with a font and a
  logo in `themes`, the host theme draws the text in the font and draws the logo with no diagnostic, while the same
  theme read as a content theme (`FromFile`) has both refused by the content scope (PM0018 and PM0019).
- `PrintMarkCompiler_Compile_HostThemeSource_AssetOutsideItsFolder_IsRefusedWhateverTheContentScope`
  (`PrintMark-Compiler-ThemeSourceHostAssetConfinement`): fonts named through `..` (one inside the content roots, one
  beside the base folder) and an image named through `..` are refused as PM0018 and PM0019 whose message says they lie
  outside the folder of the theme, with a confined and with a trusted content scope, and the text is not drawn in those
  fonts.
- `PrintMarkCompiler_Compile_HostThemeSource_ExtendsChain_EachThemeReadsItsOwnFolder`
  (`PrintMark-Compiler-ThemeSourceHostAssets`): a host theme in one folder that extends a host theme in another folder
  finds the font beside the base and the image beside the child, with no diagnostic.
- `PrintMarkCompiler_Compile_HostThemeSource_AssetMissingFromTheThemeFolder_IsNotTakenFromTheContent`: a host theme
  names a font and a layer image that its folder lacks, while the resources held in memory hold a font and an image
  under the very references that the theme makes; PM0018 and PM0019 name the missing files and the folder of the theme,
  the memory copies are never opened (the recording of the resolver shows it), the files of the theme folder that exist
  are read, and the picture of the document is still the memory resolver's.
- `PrintMarkCompiler_Compile_HostThemeSource_AssetMissingFromTheThemeFolder_ContentScopeFileIsNotUsed`: the same with a
  content scope that holds a font of the same name in its own folder: the PM0018 message is the theme's (the file and
  the folder of the theme), not a message about a file of the content.
- `PrintMarkCompiler_Compile_HostThemeSource_PicturesOfTheDocument_StayConfined`
  (`PrintMark-Compiler-ThemeSourceHostContentConfined`): a document that names a picture of the theme folder and a
  picture outside the content roots has both refused (PM0024) while the logo that the theme draws is the only image of
  the file.
- `PrintMarkCompiler_Compile_HostThemeSource_IsDeterministicAndKeepsPdfAAndAccessibilityChecks`
  (`PrintMark-Compiler-ThemeSourceHostSameOutput`): compiled twice, and as a content theme from a trusted scope, the
  same PDF/A-3 options give identical bytes; the compilation succeeds with no diagnostic above Info, the file has no
  accessibility issue, and it names the PDF/A identification.
- `PrintMarkCompiler_Compile_ThemeSource_ChangesTheOutput`: a theme that sets A4 changes the media box for the byte, the
  stream, and the file overload, with no file scope for the first two.
- `PrintMarkCompiler_Compile_ThemeSources_LayerInOrderBelowTheScalarOptions`: of two themes the later wins for a key
  they share, a key that only the earlier names survives, reversing the list reverses the winner, and the page size,
  justification, and heading numbers of the options win over both.
- `PrintMarkCompiler_Compile_ThemeSource_InvalidText_ReportsPm0012AndSkipsTheLayer`: invalid YAML, a missing header, a
  wrong version, a list root, an `extends` other than `default`, and empty, white-space, and comment-only text each give
  one `PM0012` error with the name of the theme as the source, the themes around it still apply, the file is produced,
  and the result is not a success; the empty text is called empty and a header problem names its line.
- `PrintMarkCompiler_Compile_ThemeSource_UnknownKey_ReportsWarningNamingTheSource`: an unknown key is `PM0013` (Warning)
  with the theme name and the line.
- `PrintMarkCompiler_Compile_ThemeSource_Resources_ResolveAgainstBaseFolderThroughTheScope`: a font and a layer image in
  the base folder are used through the scope of the call and through `ImageScope` (and so through the content resolver
  of the options, which the older option behaves like), with no diagnostic; with another base
  folder the same files are not found and are reported as `PM0018` and `PM0019`, and the text falls back to the bundled
  font.
- `PrintMarkCompiler_Compile_ThemeSource_ScopeRefuses_ReportsFontAndImageProblems`: a scope whose roots exclude the
  files, and a base folder that does not exist, give `PM0018` (Error) and `PM0019` with no exception, and the file is
  written.
- `PrintMarkCompiler_Compile_ThemeSource_WithoutScope_ReportsFontAndImageProblems`: the byte overload with a theme that
  names a font and an image reports `PM0018` ("no file scope") and `PM0019`, uses the bundled font, and produces the
  file.
- `PrintMarkCompiler_Compile_NoThemes_OutputIsByteIdenticalToBaseline`: a representative document (front matter,
  headings, a paragraph with inline formatting and an external link, two lists, a table, and a code block) compiled with
  a fixed creation date and no compression has the SHA-256 that the same document had at the base commit `8e314d2`, the
  last commit before theme sources existed (the constant was produced from a worktree of that commit, not by the code
  under test, and is changed only when the output of existing documents changes on purpose), the same length, one page,
  no diagnostics, and a readable PDF file. The producer text is pinned to `DemaConsulting.PrintMark` through the
  internal `CompileOptions.ProducerOverride`, because the real producer carries the version of the build, which differs
  per release and per CI run and would change the hash; so the hash and the length stay those of the base commit, and
  the other tests prove that the default output does carry the version.
- `PrintMarkCompiler_Compile_EmptyThemes_GiveTheSameOutputAsOmittedThemes`: an empty list of themes and the default
  options give the same bytes (fixed creation date, no compression), diagnostics, and page count.

- `PrintMarkCompiler_Compile_Project_IgnoresTheThemesOfTheOptions`: the themes of the options do not change a project
  compilation.
- `PrintMarkCompiler_CompileOptions_Themes_CopiesTheListAndRejectsNull`: the list is empty by default and copied when
  set, for the options and for the overrides; a null list and a null entry are rejected; the themes survive the merge of
  the front matter into the options.

#### API examples

- `PrintMarkCompiler_ApiExamples_XmlDocAndLibraryDescription_Compile`: the XML documentation file of the library (the
  members and the `NamespaceDoc` classes of both public namespaces) and the library description of the project file are
  read, and every C# example is compiled with Roslyn as a program of top-level statements against the assemblies of the
  test host, with no namespace imported for the example. No example has a compile error; the namespace documentation of
  each public namespace, a member of the help type, and the library description each have at least one example, and at
  least thirty examples are found, so a rename or a lost link of the project file fails the test instead of passing with
  nothing to check. A deliberately wrong example fails the test (checked once by hand when the test was written).

#### Projects and options

- `PrintMarkCompiler_CompileProject_UsesMetadataAndIsReproducible`: a project with metadata gives a file whose title,
  author, subject, keywords, and language come from the metadata, whose heading is numbered, and that is identical on a
  second compilation.
- `PrintMarkCompiler_CompileProject_ProjectWithErrorsOrWarnings_ThrowsOrCarriesDiagnostics`: a project with an error
  throws `InvalidOperationException`; the warnings of loading are in the result of compiling; a null project is
  rejected.
- `PrintMarkCompiler_CompileProject_ToScopeAndStream_WritesTheFile`: the scope overload writes the resolved output path,
  the stream overload writes the same bytes and leaves the stream open, and a read-only stream, a project without an
  output path, and a null scope are rejected.
- `PrintMarkCompiler_CompileProject_PandocDefinition_BuildsPdfWithMetadata`: the frozen Pandoc definition of the user
  guide loads and compiles to a file with its title, author, subject, language, and keywords.
- `PrintMarkCompiler_CompileProject_Options_WinOverProjectMetadata`: the same project compiled with and without options;
  the metadata fills what the options leave unset and the options win where given.
- `PrintMarkCompiler_CompileProject_ExplicitDefaultLanguageAndEmptyKeywords_OverrideTheProject`: a language set to the
  default `en-US` and an empty keyword list, both set explicitly, take the place of the language and the keywords of the
  project, while options that are not set leave the values of the project alone.
- `PrintMarkCompiler_Compile_PlainSourcesFrontMatter_FillsWhatTheOptionsLeaveUnset`: plain sources with overlapping
  front matter give the title of the later source, the author, and the subject of the front matter; an author option
  wins and the rest still comes from the front matter; the `date` of the front matter is the date that PDF/A needs, so
  the note that no date was given is not reported.
- `PrintMarkCompiler_Compile_PlainSourcesFrontMatter_ProblemsAreReportedLikeInAProject`: a front matter block whose root
  is a list is a warning at its file and line and the heading is still the title; a language that is not a language tag
  is an error and the result is not successful.
- `PrintMarkCompiler_CompileProject_PdfTitle_SetsInfoAndXmpTitle`: a project with a `pdf-title` template (a document
  number, the title, and an optional subtitle group) gives the expanded text as the Info title and as the XMP
  `dc:title`, the file is valid PDF/A-3 and PDF/UA, and a second compilation gives the same title.
- `PrintMarkCompiler_CompileProject_PdfTitleWithXmlAndNonAsciiCharacters_InfoAndXmpAgree` (a theory of `A3a` and
  `A3u`): a `pdf-title` with `&`, `<`, `>`, both quotes, accented and CJK letters, and an emoji is the Info title and
  the XMP `dc:title` unchanged, the XMP packet is well-formed UTF-8 XML with the metacharacters escaped, and the PDF/A
  and accessibility checks pass.
- `PrintMarkCompiler_CompileProject_PdfAuthorWithoutAuthor_IsInfoAndXmpAndNotASigner` and
  `PrintMarkCompiler_CompileProject_PdfAuthorWithAuthorList_WinsForThePdfAndLeavesTheSigners`
  (`PrintMark-Compiler-PdfProperties`; the two cases of issue 99): a project with `pdf-author: Example Co`, no `author`,
  and an approver has the Info `/Author` and the XMP `dc:creator` "Example Co" and prints no such signer; with an
  `author` list, the PDF author is the template and the pages (the text of every page) are those of the same document
  without it, the signer unchanged.
- `PrintMarkCompiler_CompileProject_PdfSubjectAndKeywords_AreInfoAndXmp`: `pdf-subject` and `pdf-keywords` give the Info
  `/Subject` and `/Keywords` and the XMP `dc:description` and `pdf:Keywords`, the keywords split, trimmed, and joined
  with a comma and a space, over a `subject` and `keywords` of the metadata.
- `PrintMarkCompiler_CompileProject_EmptyOrAbsentTemplates_FallBackToTheMetadataByteForByte`: a document with the
  templates absent, `none`, or expanding to nothing is byte for byte the same file, with the author, the subject, and
  the keywords of the metadata, and the last case reports one PM0015 note for each template.
- `PrintMarkCompiler_CompileProject_PdfAuthorBadFields_AreReportedAsInPdfTitle`: a missing field is a note at line 1 of
  the project file (the metadata source of the document, since there is no front matter; not the `metadata` key) and a
  warning in a strict project that still builds, and a late field is a PM0016 error that
  leaves the author of the metadata.
- `PrintMarkCompiler_Compile_OptionsWinOverThePdfTemplates`: the author, subject, and keywords of the options are the
  PDF information of a project and of plain sources, the templates of the plain sources are not expanded (no report),
  and without the options the plain sources use the templates.
- `PrintMarkCompiler_CompileProject_PdfAuthorReadsConstantsAndAuthorNames`,
  `PrintMarkCompiler_CompileProject_PdfPropertiesWithXmlAndNonAsciiCharacters_InfoAndXmpAgree` (a theory of `A3a` and
  `A3u`), and `PrintMarkCompiler_Compile_PlainSourcesFrontMatterPdfAuthor_IsTheAuthor`: `{author.*.name}` and
  `{theme.company}` expand, special characters, accents, and CJK letters are the same in Info and XMP for PDF/A, and the
  front matter of plain sources is read.
- `DocumentMetadata_PlaceOfMetadata_ChoosesTheFrontMatterOrTheProjectFile` (`PrintMark-Compiler-MissingFieldLocation`,
  `PrintMark-DocumentMetadata-KeyPlaces`): for a key that is set in no file, the place of the metadata is the line of
  the first key of the first front matter block, else the command-line option (`--meta`, with no line), else the
  project file at line 1, else the first source at line 1, and none when there is no source; it is never the
  `metadata` key of the project or a metadata file.
- `Paginator_Paginate_HeaderFieldWithoutValue_IsReportedAtTheMetadataAndNamesTheCell`
  (`PrintMark-Compiler-MissingFieldLocation`): a header cell that reads a missing field is reported at the metadata
  place of the layout options (information; a warning when strict) with the theme file and line of the cell in the
  message, and a layout without a place keeps the surface name.
- `PrintMarkCompiler_CompileProject_MissingFieldInHeader_IsReportedAtTheProjectFileNotTheSharedMetadataKey` (a theory of
  lenient and strict projects),
  `PrintMarkCompiler_CompileProject_UnknownSignatoryRowFields_AreReportedAtTheProjectFileAndNameTheTemplate` (the same),
  and `PrintMarkCompiler_Compile_MissingFieldInHeaderOfPlainSources_IsReportedAtTheFrontMatter`: the report is at the
  project file at line 1 (there is no front matter in the fixtures; the line of the `metadata` key is not used), or at
  the front matter of the first plain
  source, as information and as a warning when strict, the build succeeds, the message names the theme file and line of
  the header cell, of the signatory `rows` template, and of the `empty-rows` template. The places of the other sources
  of metadata (a metadata file, the front matter of a project, `--meta`, a Pandoc defaults file with or without a frame)
  are verified at the `ProjectLoader` unit (`PrintMark-ProjectLoader-MetadataPlace`).
  `PrintMarkCompiler_CompileProject_SignatoriesEmptyKeySetNowhere_IsReportedAtTheFrontMatterOfTheDocument` (a theory,
  with and without a `metadata` block in the project; #103): `{reason}` in the `empty` text of a signatory group, set
  in no file, is reported at `a.md` line 2, the front matter of the document, in both runs, and the message asks for
  the value "in the metadata of this document (the location of this message)" and names no project file.
  `PrintMarkCompiler_CompileProject_SignatoriesEmptyIndexOutOfRange_IsReportedAtTheKeyOfTheList`: `{approver.0.name}`
  with `approver: []` in the project is still reported at the line of the `approver` key, with the earlier message.
  `PrintMarkTool_NativeProject_SignatoryRowFieldReports_NameTheNearestKeyThatExists` (with the tool as a process): a
  missing field of a signatory row or of `empty-rows` is reported in the form `Info: file:line: PM0015:` at the file
  and line of its nearest key that exists (`author.0` for `{author.0.email}`, the empty `approver` list for
  `{approver.0.email}`), and a missing theme constant at the theme file and line of its template.
  `PrintMarkTool_NativeProject_TemplateWithOnlyAClosingBrace_NamesTheThemeFileAndLine`: a header cell that is only `}`
  is reported as `PM0016` at the theme file and line, not at the surface name.
- `PrintMarkCompiler_PdfTitle_Precedence_OptionsAndOverridesWinOverTheTemplate`: the title of the compiler options and
  the title of the project overrides win over the template, the template wins over `title`, and the front matter of
  plain sources works the same way.
- `PrintMarkProject_Load_InvalidArguments_ThrowArgumentExceptions`: a null scope, a null or white-space path, and a null
  or empty list of files are rejected; a missing project file is an error of the project, not an exception.
- `PrintMarkProject_Load_OutputAndOutputDirectory_AreRefused` (`PrintMark-Compiler-ProjectOutputOptions`): overrides
  with both `Output` and `OutputDirectory` make `Load`, the host form of `Load`, and `LoadFiles` throw an
  `ArgumentException` that names `overrides`, and an empty or white-space `OutputDirectory` is refused for `Load` and
  `LoadFiles`.
- `PrintMarkProject_LoadFiles_MarkdownFilesOnly_AreOneDocumentWithTheOverrides`: a list of files compiles with the title
  and a metadata value of the overrides, and changing the dictionary afterwards does not change the overrides.
- `PrintMarkCompiler_CompileProject_Strict_UnresolvedLinkIsAnErrorOtherwiseAWarning`: the same broken link is an error
  with its source and line (and a result that is not successful) in a strict project and a warning otherwise, with the
  text kept.
- `PrintMarkCompiler_CompileProject_Strict_UnresolvedFileLinkIsAnErrorOtherwiseAWarning`: a link to a file outside the
  document without a base address (`PM0006`) is an error with its source and line (and a result that is not
  successful) in a strict project and a warning otherwise, with the text kept in both.
- `PrintMarkCompiler_CompileProject_Strict_MissingOrDamagedFigureImageIsAnErrorOtherwiseAWarning`: a file with a figure
  whose image is missing (`PM0024`) and a figure whose file is not an image (`PM0025`) gives two errors with their lines
  (and a result that is not successful) in a strict project and two warnings (and a successful result) otherwise; the
  lines `[Image: Missing picture]` and `[Image: Damaged picture]` are in the PDF file in both.
- `PrintMarkCompiler_CompileProject_Strict_MissingLayerImageOnACoverIsAnErrorOtherwiseAWarning`: a logo of the template
  of a cover whose file does not exist is `PM0019` as an error in a strict project (and a result that is not
  successful) and as a warning otherwise.
- `PrintMarkCompiler_CompileProject_Strict_OtherLayoutWarningsStayWarnings`: an unknown span class (`PM0036`) in a
  strict project stays a warning and the result is successful, so only the image problems, the diagram or chart that
  cannot be drawn (`PM0026`), the lost vector drawing (`PM0038`), the missing glyph (`PM0035`), and the text overflow
  (`PM0022`) of the layout stage are made errors.
- `PrintMarkCompiler_Compile_ParameterTheKindDoesNotUse_IsPM0044AndStrictMakesItAnError`,
  `PrintMarkCompiler_Compile_UnknownAttribute_IsPM0044InMemory`,
  `PrintMarkCompiler_Compile_StrictProject_PM0044FailsTheBuild`, and
  `PrintMarkCompiler_Compile_UnknownFragmentParameter_IsPM0044AndStrictMakesItAnError` (in
  `PrintMarkCompilerPictureOptionsTests.cs` and `PrintMarkCompilerFormatTests.cs`,
  `PrintMark-Compiler-StrictModePictureOptions`): a theme on a page of a PDF file, a PNG file, a page on a diagram, a
  chart parameter that the chart does not declare, a fragment parameter that the kind does not use (under every way of
  giving the compiler its files), and an attribute that nothing reads (for a figure, a picture in a line of text, and a
  fence, compiled in memory) are one `PM0044` warning that names the option, with the picture drawn and the result
  successful; `ApplyStrictToLayout` makes the layout ones errors, and a strict project loaded from files fails on the
  attribute of the parser and on the option of the layout, while the same project that is not strict succeeds with the
  warning. `PrintMarkCompiler_Compile_UnusableOptionValue_IsPM0025`: a size together with a scale and a theme that does
  not exist are the warning `PM0025` and the text of the image is written.
- `PrintMarkCompiler_Compile_MathProblem_IsShownAsSourceAndReportedAsPM0045` (a theory of an unsupported command, a
  syntax error, and a character that no font has), `PrintMarkCompiler_Compile_StrictProject_MathProblemFailsTheBuild` (a
  theory of an inline equation, a labeled display equation, a heading, a table cell, and link text, each with a
  problem), `PrintMarkCompiler_Compile_MathInHeadingCellAndLink_IsDrawnAndNotReported`,
  `PrintMarkCompiler_Compile_MathProblemInEveryPlace_IsPM0045AndAnErrorWhenStrict`, and
  `PrintMarkCompiler_Compile_ProjectWithMath_IsStrictCleanAtEveryPdfALevel` (in `PrintMarkCompilerMathTests.cs` and
  `PrintMarkCompilerMathContextTests.cs`, `PrintMark-Compiler-StrictModeMath`): an equation that cannot be drawn is one
  `PM0045` warning of the source and the line, with the reason (`\foo`, `syntax error`, or `no glyph`) in the message,
  the result is successful, and the text of the PDF file holds the TeX as typed and no formula element; a strict project
  loaded from files fails with `PM0045` as an error for each of the documents while the same project that is not strict
  succeeds with the warning, and this holds in a heading, a pipe table cell, a caption, a list item, a term, a
  definition, link text, a footnote, and an admonition (a theory of nine places, each with one warning and one error and
  no formula); math that can be drawn in a heading, a table cell, and the text of a link is no warning, the equations
  are the four formula elements of the structure, no dollar sign is in the text of the body, and the file has no finding
  of the accessibility checker; and a strict project of two files with inline, display, and numbered math, with
  references both ways, compiles with no diagnostic at each PDF/A level, with three formula elements, the numbers read
  as "Equation 2" and "Equation 1", and no finding of the accessibility checker.
- `PrintMarkCompiler_Compile_HeadingMath_BookmarksAndTitleArePlainTexWithoutADiagnostic`,
  `PrintMarkCompiler_Compile_MetadataTitleWithDollarSigns_IsKeptAsTyped`, and
  `PrintMarkCompiler_Compile_ProjectWithMathInEveryPlace_IsStrictCleanPdfAAndAccessible`
  (`PrintMark-Compiler-MathPlainText`): the headings `The $x^2$ law` and `Sub $\alpha$ part` are the titles of the
  bookmarks with the TeX as typed, the title of the file is the first heading as typed (`The $x^2$ law`), a title of the
  metadata with dollar signs is kept as typed, nothing is reported (also in a strict project with a table of contents
  and the lists), and the headings still draw their equations as formula elements.
- `PrintMarkCompiler_Compile_FrontMatterMathOff_LeavesTheDollarSignsAsText`,
  `PrintMarkCompiler_Compile_ProjectMathOff_LeavesTheDollarSignsAsText`,
  `PrintMarkCompiler_Compile_MathOffInEveryPlace_LeavesTheDollarSignsAsText`, and
  `PrintMarkCompiler_Compile_Currency_IsNotMath` (`PrintMark-Compiler-MathSwitch`): a document whose front matter says
  `canvasnet-math: false` shows TeX that would be a problem, a display equation, and its label as the text that was
  typed, with no diagnostic and no formula, while the same text with `true` reports `PM0045` and gives another file; a
  document with math in every place (a heading, a table, a caption, a term, a link, a list, and a footnote) shows the
  dollar signs of each of them as text, with no formula and no diagnostic; a
  project with the metadata `canvasnet-math: false`, and the same project with the override of the metadata, give the
  same bytes with no diagnostic, also when strict, and the project without either fails with `PM0045` as an error;
  prices (`$5 and $6`, `$20,000 and $30,000`), an escaped dollar sign, and a spaced `$ b $` are text with no diagnostic
  and no formula, with math on.
- `PrintMarkCompiler_Compile_MathInEveryPlace_IsAFormulaInTheElementOfItsPlace`,
  `PrintMarkCompiler_Compile_MathInEveryPlace_KeepsTheReadingOrderOfTheStructure`,
  `PrintMarkCompiler_Compile_MathInEveryPlace_IsDrawnWithOperationsInTheContentStream`,
  `PrintMarkCompiler_Compile_MathOnAColoredBackground_DrawsNoWhiteBox`,
  `PrintMarkCompiler_Compile_ProjectWithMathInEveryPlace_IsStrictCleanPdfAAndAccessible` (a theory of PDF/A-3a, 3b, and
  3u), `PrintMarkCompiler_Compile_ProjectWithMathInEveryPlace_IsDeterministic`,
  `PrintMarkCompiler_Compile_InMemoryMathInEveryPlace_IsPdfAAndAccessible` (a theory of the same three levels),
  `PrintMarkCompiler_Compile_LinkMath_KeepsTheLinkAreaOverTheEquation`,
  `PrintMarkCompiler_Compile_FootnoteDefinitionAndAdmonitionMath_AreFormulasInTheirElements`, and
  `PrintMarkCompiler_Compile_HeadingMathProblem_IsReportedOnceAlsoWithATableOfContents` (in
  `PrintMarkCompilerMathContextTests.cs`, `PrintMark-Lib-TexMathEveryPlace`, `-TexMathTableRows`, `-TexMathLinks`,
  `-TexMathBackground`, and `-TexMathEveryPlaceOutput` and `PrintMark-Lib-TexMathReported` and `-TexMathSwitch`): a
  document with math in a heading, the header and a body cell of a table, a caption, an ordered, an unordered, and a
  task list item, a quotation, an admonition, a term and a definition, emphasis and strong text, a link, and a footnote
  compiles with no diagnostic, and its sixteen equations are formula elements with the TeX as alternative text inside
  `H1`, `Link`, `TH`, `TD`, `Caption`, `P`, `Lbl`, and `P` of the note as listed, with no figure and no finding of the
  accessibility checker, and its elements other than the formulas are the same, in the same order and depth, as those of
  the document with a letter in place of each equation; a document with fractions in a heading, a cell, and a caption
  has three more filled paths than the one with letters in their place, no image, and no text of the TeX outside the
  replacement text; the equation in a table header adds only the clip rectangle of its box to the page, so that no white
  box is painted over the color of the header; a project with a table of contents and lists of tables and figures, a
  figure whose caption has an equation (its alternative text is the caption as typed), and math in every place is strict
  clean at each PDF/A level, valid, accessible, with the formulas inside the links of the entries of the contents and
  the lists and inside the caption of the figure and a bookmark `1 Heading $E$ title`, and gives the same bytes on a
  second compile and other bytes than the project with letters; a link with an equation has three clickable areas that
  cover the link text without a gap wider than a space, one of them described by the TeX, in one link element that holds
  the formula; a footnote, a definition list, and an admonition have their formulas inside the `Note`, the `Lbl` of the
  term, and the paragraphs of the box; and a heading with an equation that has a problem is one `PM0045`, not one more
  for its entry in the contents, whose text shows the source.
- `PrintMarkCompiler_Compile_Math_IsPdfAAndAccessible` (a theory of PDF/A-3a, 3b, and 3u),
  `PrintMarkCompiler_Compile_Math_IsDeterministic`,
  `PrintMarkCompiler_Compile_Math_IsFormulaStructureWithTheTexAsAlternativeText`,
  `PrintMarkCompiler_Compile_NumberedMath_HasNumbersReferencesAndReplacementText`, and
  `PrintMarkCompiler_Compile_Math_IsDrawnAsVectorsNotImages` (same file, the system behavior of TeX math, which the
  requirements `PrintMark-Lib-TexMath`, `-TexMathNumbered`, `-TexMathFormula`, and `-TexMathOutput`,
  `PrintMark-StructureTagger-Formula`, and `PrintMark-PdfRenderer-FormulaText` trace to): a document with inline,
  display, and numbered equations compiles with no diagnostic and no finding of the accessibility checker, at each PDF/A
  level, the equations are the formula elements of the structure in reading order with the TeX as their alternative text
  and there is no figure, the page text holds the numbers `(1)` and `(2)` and "Equation 1" and "Equation 2" with the TeX
  as the replacement text of the drawings, a display equation is drawn with path and text operators and no image object,
  and two compilations give the same bytes, which differ from those of the document without the dollar signs.
- `PrintMarkLibrary_VectorFallback_SvgWithPattern_WarningAndAStrictProjectFails` (system test in
  `PrintMarkLibraryFeatureTests.cs`, `PrintMark-Compiler-StrictModeImages`, `-StrictModeImagesPlain`, and
  `-StrictModeOthersStay`): an SVG with a pattern in a project that is not strict gives one `PM0038` warning and a
  successful result; in a strict project the same diagnostic is an error and the result is not successful.
  `PdfRenderer_Render_FigureVector_Fallback_UntranslatableDiagram_PixelsWithWarningPM0038` (in
  `Layout/FigureVectorRenderingTests.cs`) shows the same for a diagram whose SVG the translator cannot draw exactly:
  `ApplyStrictToLayout` keeps the warning without strict and makes it an error with strict.
- `PrintMarkCompiler_CompileProject_Strict_TextThatDoesNotFitALayerIsAnErrorOtherwiseAWarning`
  (`PrintMark-Compiler-StrictModeOverflow`): the text of a layer that is longer than its box is the error `PM0022` and
  the result is not successful in a strict project, and a warning that leaves the result successful otherwise.
- `PrintMarkCompiler_ApplyStrictToLayout_TextOverflowWarning_BecomesAnErrorOnlyWhenStrict`
  (`PrintMark-Compiler-StrictModeOverflow`): the text overflow warning becomes an error only when strict, a note of the
  same code and the other layout warnings do not change, and nothing changes when not strict.
- `PrintMarkLibrary_Fonts_UncoveredCharacter_IsPM0035WarningAndErrorWhenStrict` (system test in
  `PrintMarkLibraryFeatureTests.cs`, `PrintMark-Compiler-StrictModeCharacters`): `ApplyStrictToLayout` makes the
  `PM0035` of a character that no face covers an error in a strict project (and the result unsuccessful) and leaves it a
  warning otherwise, with the question mark in the text in both.
- `PrintMarkCompiler_Compile_PlainSourcesMissingImage_IsAWarningAndSucceeds`: without a project (no strict mode) a
  missing figure image is a `PM0024` warning and the result is successful.
- `PrintMarkLibrary_BodyWeightTheFamilyLacks_IsOneWarningForManyRunsOfText`,
  `PrintMarkLibrary_BodyWeightTheFamilyLacks_IsAnErrorInStrictMode`, and
  `PrintMarkLibrary_DistinctRequests_AreReportedOnceEachInAStableOrder` (system tests in
  `PrintMarkLibraryFaceFallbackTests.cs`, `PrintMark-Compiler-StrictModeFaces`, `PrintMark-Lib-FaceNotAvailable`): a
  Light body and table in Liberation Sans over sixty paragraphs, twenty list items, and twenty rows give exactly one
  `PM0052` Warning, with the bold header and strong words and the inline code reporting nothing and the result
  successful; the same project in strict mode gives the same message as an Error and the result is not successful; a
  Thin heading, a Light body, and emphasis in it (Light Italic) give three findings in the order Thin, Light, Light
  Italic, the same on a second compilation.
- `PrintMarkLibrary_StandardCasesAndExactWeights_ReportNothingInStrictMode` (a theory over the built-in theme,
  Liberation Serif, Noto Sans, Montserrat with an ExtraBold heading, a Light Montserrat body, and a bold Liberation Mono
  body), `PrintMarkLibrary_BundledFamilyWithTwoWeights_ReportsOnlyTheWeightsItLacks` (`bold: true` and `weight: bold`
  report nothing in Liberation Mono, `weight: light` is one finding for Liberation Mono), and
  `PrintMarkLibrary_InlineCodeInExtraBoldAndLightText_ReportsNothing` (inline code in an ExtraBold heading, a Light
  paragraph, and a table cell never asks Liberation Mono for 800 or 300): bold, italic, bold italic, a table, inline
  code, and Greek, an arrow, and an emoji drawn by other families of the chain report nothing in a strict project.
- `PrintMarkLibrary_CustomFamilyWithoutBoldAndItalic_IsReportedUntilTheFacesAreDeclared`
  (`PrintMark-Compiler-StrictModeFaces`): a custom family with a regular face only gives `PM0052` for Italic, Bold, and
  Bold Italic under the name of the family, and the same family that names the regular file for the `bold`, `italic`,
  and `bold-italic` keys compiles strict clean with no diagnostic.
- `PrintMarkLibrary_SvgTextWeightTheFamilyLacks_IsSilent` (a theory over strict mode),
  `PrintMarkLibrary_ThemeWeightLightOnLiberationMono_IsReportedWithItsPlace` (a theory over strict mode),
  `PrintMarkLibrary_SvgTextNextToThemeRequest_DoesNotChangeTheOncePerKeyReport`, and
  `PrintMarkLibrary_LayerTextWeightTheFamilyLacks_IsReported`: SVG labels at the weights 100, 300, and 900 in Liberation
  Sans give nothing, in strict mode too; a Light Liberation Mono body gives one `PM0052` (an Error when strict) whose
  message is "The font 'Liberation Mono' has no Light face; its Regular face is used instead (theme 'theme.yaml', style
  'body', key 'weight')." plus the advice, with `theme.yaml` and line 4 as the source and line; the same document with
  an SVG that asks Liberation Mono for 300, 600, and Light Italic gives that one finding unchanged; and a cover text
  layer with a Thin title is one finding, so the layers go through the same report as the body.
- `PrintMarkCompiler_Compile_LinkBaseUrl_MakesLinksToOtherFilesAbsolute`: a link to a file outside the document is
  reported and written as text without the option, and is a link annotation to the base address plus the path with it.
- `PrintMarkCompiler_CompileProject_LinkBaseUrl_ResolvesLinksOutsideTheProjectFolder` (issue 79, a theory over a trusted
  and a contained scope with the outside file present or absent): links one level up, to a file that does not exist,
  and two levels up from a subfolder become annotations that step up from the project's `link-base-url`, with no
  diagnostic in a strict project; the contained scope, which refuses paths outside the project folder, makes no
  difference because only the address is made.
- `PrintMarkCompiler_Compile_ImageScope_ReadsPicturesRelativeToTheMarkdownFile`: a picture next to the Markdown file is
  drawn with the scope and reported as not found without one.
- `PrintMarkCompiler_Compile_ByteAndStreamOverloads_WriteNoFileAndReadOnlyThroughImageScope`: the byte and the stream
  overload, with `ImageScope` set, draw the picture beside the in-memory source and the image that an in-memory theme
  names (two images, no diagnostic, the same bytes from both overloads) and leave the folder with exactly the files that
  it had; without the scope the picture is `PM0024`, the theme image is `PM0019`, and nothing is drawn.
- `PrintMarkCompiler_Compile_SvgNamingAFileOutsideTheScope_NeverDrawsTheFile` (in
  `PrintMarkCompilerFileAccessTests.cs`): an SVG file that names a real, readable PNG or SVG file outside the folder of
  the scope (by absolute path, `xlink:href`, `file:` reference, `..`, a nested SVG, or `use`) is compiled with a scope
  that confines file access (within and block) by the overload that writes through the scope, the byte overload
  with an image scope, the stream overload, and a loaded project, and none of the four PDF files has a pixel of the
  unique color of the file; the refusal is reported as a warning of the file access.
- `PrintMarkCompiler_Compile_PicturesInsideTheScope_AreDrawnAndSoAreTheirLinks`: the positive control: a picture file
  and an SVG that draws the color itself are in the PDF file by the same four ways (so the count of pixels sees a file
  that is drawn), and an SVG that names a file inside the folder has it read through the resolver of the compile and
  drawn, in a scope that confines file access and in a trusted one.
- `PrintMarkCompiler_Compile_SvgNamingAFileOutsideTheBase_TrustedScopeReadsIt`: a trusted scope, which follows whatever
  it is asked for, reads the file that an SVG names outside its base folder (by absolute path, `xlink:href`, `file:`
  reference, or `..`) by every way of compiling, because the resolver is the whole policy; the same SVG files are
  refused by the confined scopes (the test above).
- `PrintMarkCompiler_Compile_PlantUmlIncludeOutsideTheBase_TrustedScopeReadsIt`: a trusted scope reads the included file
  of a PlantUML diagram outside its base folder (by absolute path or `..`) and draws the diagram with no report; the
  confined scopes refuse the same diagram.
- `PrintMarkCompiler_Compile_ChartDataNextToTheChart_IsDrawnOnEveryWay` and
  `PrintMarkCompiler_Compile_ChartDataOutsideTheRoots_RefusedWhenConfinedAndLoadedUnderFollow` (in
  `PrintMarkCompilerFileAccessTests.cs`, `PrintMark-Compiler-PictureFileAccess`, `-PictureFileRefusal`,
  `-PictureFileRefusalStrict`, and `-PictureWithoutFiles`): by the four ways of compiling, a chart (a fence and a file)
  with its CSV beside it is drawn with the labels of the file and no diagnostic under a trusted scope and under a scope
  that confines file access (within and block); a chart whose data file lies outside the roots is a `PM0026` warning
  that names the confinement under the confined scope, with none of the file in the document, and is drawn with the text
  of the file under the trusted scope.
- `PrintMarkTool_ChartDataFile_LoadedInsideTheRootsRefusedOutsideAndStrictFails` (in `IntegrationTests.cs`,
  `PrintMark-Compiler-PictureFileAccess`, `-PictureFileRefusal`, `-PictureFileRefusalStrict`, and
  `-PictureWithoutFiles`): the tool draws the data beside a chart with `--strict` under the default and under
  `--allow-root docs`; a chart whose data file is outside the root is drawn from the file by default, and under
  `--allow-root` is a `Warning:` with `PM0026` that names the confinement (exit code 0) and, with `--strict`, an
  `Error:` with exit code 1 and no PDF file.
- `PrintMarkCompiler_Compile_DiagramNamingAFileOutsideTheScope_IsReportedAndNeverRead`: a Vega-Lite chart whose data
  file (with no scope or a confining scope), and a PlantUML diagram whose included file (with no scope or a confining
  scope), is a real, readable file outside the folder (by absolute path or
  `..`), written in the Markdown, is reported once as `PM0026` and shows nothing of the file (no unique text, no pixel
  of its color).
- `PrintMarkCompiler_Compile_DiagramWithNoScope_IsVectorWithNoNoteOnEveryOverload` (`PrintMark-Compiler-VectorScope` and
  `PrintMark-Compiler-PictureFilesNoScope`, in `PrintMarkCompilerVectorScopeTests.cs`): a Mermaid diagram compiled by
  the byte overload and by the stream overload with no image scope has no image object in the file, its labels as text,
  the same bytes from both overloads, and no warning, error, or `PM0038`, because the diagram is drawn in memory,
  whatever the file access.
- `PrintMarkCompiler_Compile_DiagramWithContainedScope_IsVectorOnEveryWay` (same file): with a scope that confines file
  access (the link modes within and block, two cases of one scenario, one root) the diagram and an SVG file of the same
  folder are drawn as paths and text with no image object and no note, by the overload that writes through the scope,
  the byte overload, the stream overload, and a loaded project; the folder holds only the two files that the test
  wrote.
- `PrintMarkCompiler_Compile_DiagramWithTrustedScope_IsVectorWithNoNoteOnEveryWay` (same file): with a trusted scope the
  same four ways draw the diagram with no image object, with its labels as text, with no diagnostic, and the byte
  overload and the stream overload give the same bytes; the folder holds only the Markdown file (no temporary folder or
  file of the library is made).
- `PrintMarkCompiler_Compile_SvgFile_IsVectorWhicheverScopeItIsReadThrough` (same file, with a confining and a trusted
  scope): an SVG file read through the scope is paths and text with no image object and no diagnostic by every way.
- `PrintMarkCompiler_Compile_DiagramsWithTheirOwnContent_AreDrawnWithNoError`: the same diagrams with their data inline
  compile with no error by each of those scopes, so that the report above is the file access.

#### Content resolver (`PrintMarkCompilerResourcesTests.cs`)

- `PrintMarkCompiler_Compile_Resources_EveryWayOfProvidingFiles_DrawsTheWholeDocument` for
  `PrintMark-Compiler-Resources` (a theory over the ways: a trusted scope, a scope with the link mode within, a scope
  with block, memory, memory over a scope, and memory alone through the byte overload, called `resources-only`; the case
  with no resolver is the next scenario): a document with a picture, a chart with its data file, an SVG with a link, and
  a theme with a font and an image is compiled with every file found: the picture and the file that the SVG links to are
  in the PDF file, the chart is a vector drawing with the labels of its data file, and nothing is reported.
- `PrintMarkCompiler_Compile_Resources_None_ReportsEveryFileThatTheDocumentNames` (`PrintMark-Compiler-ResourcesNone`):
  with no resolver the picture and the SVG file are not found, the data file of the chart is refused, every file that
  the document names is reported, and the document is still produced.
- `PrintMarkCompiler_Compile_Resources_SameBytesEveryRun` for `PrintMark-Compiler-ResourcesSameBytes` (a theory over the
  ways): the output of every way is the same on every run, and from several threads at once.
- `PrintMarkCompiler_Compile_Resources_MemoryAndFiles_SameBytes` (`PrintMark-Compiler-ResourcesSameBytes`): the same
  document from memory and from files gives the same bytes, so the resolver is where the files come from and never a
  part of the output.
- `PrintMarkCompiler_Compile_Resources_InMemory_PdfAAndAccessibilityPass` for `PrintMark-Compiler-ResourcesPdfAChecks`
  (a theory over the PDF/A levels A, B, and U): the PDF file of a compilation from memory is a valid PDF/A-3 file, the
  accessibility check finds nothing, and nothing is reported.
- `PrintMarkCompiler_Compile_Resources_InMemory_AsksOnlyForTheFilesOfTheDocument`
  (`PrintMark-Compiler-ResourcesOnlyNamedFiles`): a compilation entirely in memory asks only for the files of the
  document, as locations in the resolver relative to the Markdown source, never for a file system path, and reads each
  of them.
- `PrintMarkCompiler_Compile_Resources_DocumentWithoutFiles_NeverAsksTheResolver`
  (`PrintMark-Compiler-ResourcesOnlyNamedFiles`): a resolver that throws for everything is never asked when the document
  names no file (a diagram written in the Markdown included).
- `PrintMarkCompiler_Compile_Resources_WithAScopeThatWrites_ResolverReadsAndScopeWrites`
  (`PrintMark-Compiler-ResourcesScopeWrites`): the overload that writes a file, given a resolver and a scope, reads the
  content through the resolver and writes only the PDF file through the scope: the folder of the scope holds nothing but
  the output.
- `PrintMarkCompiler_Compile_Resources_ImageScopeStillWorksAndTheResolverWinsOverIt`
  (`PrintMark-Compiler-ResourcesImageScope`): the older image scope reads the content when no resolver is set, and the
  resolver wins when both are set.
- `PrintMarkCompiler_Compile_ResourceLimits_PictureOverTheLimit_IsReported` (`PrintMark-Compiler-ResourceLimits`): a
  picture over the size limit of the options is reported with its reason and the document is still produced.
- `PrintMarkCompiler_Constructor_NegativeResourceLimit_Throws`: a negative limit is a mistake of the caller that is
  reported when the compiler is created.
- `PrintMarkCompiler_Compile_Resources_Overlay_AbsolutePathReachesTheLowerScopeOnlyFromMemoryOnTop`
  (`PrintMark-Compiler-ResourceOverlay`): with memory over a scope a picture named by its absolute path outside the
  folder of a trusted scope is read, and one outside the roots of a contained scope is reported with the reason of the
  roots; with the scope on top the same absolute path is refused by a contained scope and memory is never asked.
- `PrintMarkCompiler_Compile_Resources_ThemeAssetsInMemory_FontAndImageAreUsed`
  (`PrintMark-Compiler-ResourcesThemeAssets`): the font and the image of a theme are read from the content resolver,
  from memory: the custom font is used for the text, the image is drawn, and nothing is reported, with no file.
- `PrintMarkCompiler_Compile_Resources_ThemeWithItsOwnResolver_FontAndImageAreUsed`
  (`PrintMark-Compiler-ResourcesThemeAssets`): a theme with a resolver of its own has its font and image read through it
  when the content resolver does not have them, so a theme can ship its assets apart from the content.
- `PrintMarkCompiler_Compile_Resources_MarkdownSourceFromResource_PicturesAreNextToIt` (`PrintMark-Compiler-Resources`):
  a source read with `MarkdownSource.FromResource` is named by its location, so the pictures that it names are looked
  for next to it.
- `PrintMarkCompiler_Compile_PdfALevel_IdentifiesTheFileAndRecordsADate`: level B with a date, level U without one (the
  fixed date and the note `PM0033`), and no level give the expected identification, dates, and checker results.
- `PrintMarkCompiler_Compile_PdfAWithoutDate_RecordsTheFixedDateNeverTheClock`: PDF/A and attached sources without a
  date from the options or the metadata record the fixed date 1970-01-01 (not a date of today) and report `PM0033`;
  this is the one exception to the rule that a date is recorded only when it is supplied.
- `PrintMarkCompiler_CompileProject_PdfA_FollowsProjectAndOptionsWin`: `pdfa` and `date` of a project give the
  identification and the date, and an option of none wins.
- `PrintMarkCompiler_SystemFonts_*` (`PrintMark-Compiler-SystemFonts`, `-SystemFontsOff`, `-SystemFontsBundledFirst`,
  and `-SystemFontsReported`, in `PrintMarkCompilerSystemFontTests.cs`): the option `UseSystemFonts` and the installed
  fonts, which are the fixture fonts that the test gives through the internal face source of the options and never the
  fonts of the machine. `_Off_NeverConsultsTheInstalledFonts`: with the option off, a face source that fails when asked
  is never asked, the bytes equal those of a compilation without the source, and the ideograph is `?` with one `PM0035`
  and no note. `_On_InstalledFontDrawsTheCharacterOnlyItHas`: the ideograph is in the text of the file (the text mapping
  is right), in another font than the surrounding bundled text, with no `PM0035` and one information note that names the
  file. `_On_UsedManyTimes_IsReportedOnce`: a heading, body text, bold text, a list, and a table that use the faces give
  one note for the regular face and one for the bold face. `_On_StrictProject_AcceptsTheNoteAndKeepsPM0035ForTheRest`: a
  strict project succeeds with the note, and a character that only the face that forbids embedding has is an error
  `PM0035` without the suggestion. `_Project_OptionOfTheCompilerApplies`: the option of the compiler reaches a loaded
  project, which has no key for it. `_On_PdfAAndAccessibilityPass` (a theory over the PDF/A levels A, B, and U): no
  warning or error, the characters in the text, no accessibility issue, and every embedded font holds the glyphs that
  the pages draw. `_On_OutputIsDeterministicAndBundledTextIsUnchanged`: the same input with the option twice gives the
  same bytes, and text that the bundled fonts cover gives exactly the bytes of a compilation without the option and no
  note. `_On_BundledFontWinsForACharacterBothHave`: the letter A that the fixture has too is drawn with the bundled
  font. `_On_ThemeFontStillWins`: a project with a custom body font draws the text in it and only the ideograph in the
  installed face. `_Off_MissingCharacterOfACommonScript_SuggestsTheOption` (a theory over CJK, kana, Hangul, Thai,
  Devanagari, and Arabic characters that no bundled font has) and
  `_MissingCharacter_SuggestionOnlyForAScriptAndOnlyWhenOff`: the message names the script, the option, and the
  dependence on the machine only with the option off and only for such a script; the code, the severity, and the success
  of the result do not change.
- `PrintMarkCompiler_ThemeFallbackFonts_*` (`PrintMark-Compiler-ThemeFallbackFonts`, `-ThemeFallbackFontsOrder`, and
  `-ThemeFallbackFontsDiagnostics`, in `PrintMarkCompilerThemeFallbackFontTests.cs`): the fallback fonts of the theme,
  with the CJK fixture font (a subset of Noto Sans JP) read from memory or from a scratch project beside the theme.
  `_KeyWithoutSystemFonts_NeverConsultsTheInstalledFonts`: with the key and the option off, a face source that fails
  when asked is never asked, for text that the theme font covers and for a Hangul syllable that nothing covers (which is
  one `PM0035` naming the theme fallback fonts and advising to add a font to the list). `_OutputIsDeterministicAndValid`
  (a theory over no PDF/A and the levels A, B, and U): a heading, body, bold text, a list, and a table with ideographs
  give the same bytes twice, no warning or error, the characters in the text, no accessibility issue, and every embedded
  font holds the glyphs that the pages draw, with the bundled and the theme font both embedded.
  `_LayeredThemes_ListInOneAndFontInAnother`: the font in one theme source and the list in another work together and a
  later source with `none` brings the five `PM0035` back.
  `_WithSystemFonts_ThemeFontDrawsWhatItHasAndInstalledFontTheRest`: with the key and the option, the ideograph that
  both have is in the theme font, the Hangul syllable in the installed fixture, nothing is `PM0035`, and the one
  `PM0046` note names only the Hangul syllable. `_WithoutTheKey_ReportsPM0035WithTheThemeSuggestionFirst`: the same text
  with the font defined but not named gives five `PM0035` warnings whose message names `typography.fallback-fonts`
  before `--system-fonts`, the question marks in the text, and a failing strict project.
  `_UnknownName_IsAnErrorAndTheCharactersAreReported`: a name that the theme does not define is one error that names the
  key and the name, and the five characters are still reported.
  `_MissingFontFile_IsReportedOnceAndCharactersAreMissing`: a font file that is not there is one `PM0018` error and the
  characters are `PM0035` warnings.
- `PrintMarkCompiler_CheckPdfA_Findings_AreWarningsOrErrorsWhenStrict`: (in `PdfAAttachmentTests.cs`, cited from there)
  a file without the identification gives findings with the PDF/A code, warnings or errors when strict.
- `PrintMarkCompiler_CompileProject_PdfAWithSignatureFields_ReportsTheErrorWithoutCheckerFindings`: a PDF/A level
  together with empty signature fields gives the one `PM0032` error and no `PM0034` finding, because the file makes no
  PDF/A claim and the checker findings would only repeat the refusal.
- `PrintMarkCompiler_Compile_AttachSources_EmbedsEachSourceOnce`: each source is embedded once with its name (relative
  to the folder of the project, not to the working folder), the Markdown media type, and its exact UTF-8 text; without
  the option nothing is embedded. (That the names and the bytes do not depend on the working folder is also proved with
  two working folders by the ProjectLoader tests
  `ProjectLoader_CompilePlainFiles_AttachedSourceNames_DoNotDependOnWorkingFolder` and
  `ProjectLoader_CompileProject_AttachmentsAndSources_GiveIdenticalBytesFromTwoWorkingFolders`.)
- `PrintMarkCompiler_Compile_AttachSourcesThroughParentFolders_NamesDoNotDependOnBaseFolder` (bug B4, the rest): sources
  that are reached through `..` (one in a folder beside the working folder) are compared as full paths, named relative
  to the common folder of their real folders, and give the same names and the same bytes from two base folders.
- `PrintMarkCompiler_CompileProject_DuplicateAttachmentName_IsLeftOutWithWarning`: an extra file with the name of an
  attached source is left out with a warning and the other extra file is embedded.
- `PrintMarkCompiler_CompileProject_RevisionsAndSignatoriesParts_PrintTheMetadata`: the revision table has the revisions
  in the order written, the signatories part lists the signers, both with structure and no accessibility finding.
- `PrintMarkCompiler_GeneratedParts_HasRevisions_ZeroOneAndManyEntries` (`PrintMark-Compiler-OmitEmptyRevisions`): a
  missing key and an empty list have no revisions; one entry (a map or a text), a single value, and many entries have.
- `PrintMarkCompiler_Revisions_ShowEmptyFalse_NoRevisions_OmitsThePart` (`PrintMark-Compiler-OmitEmptyRevisions`): with
  no revisions (a missing key, and an empty list) a project of a revisions part with `show-empty: false` and a body
  has one page, no heading and no empty text of the part, a single outline item for the body, and no finding.
- `PrintMarkCompiler_Revisions_ShowEmptyFalse_OneRevision_KeepsThePartAndItsTable`
  (`PrintMark-Compiler-OmitEmptyRevisions`): with exactly one revision the part stays with its heading and a table row
  on its own page, and the outline lists it.
- `PrintMarkCompiler_Revisions_ShowEmptyTrueOrAbsent_KeepsHeadingAndEmptyText`
  (`PrintMark-Compiler-OmitEmptyRevisions`): with `show-empty: true` and with no key the document has the two pages that
  it always had, the heading and the text "No revisions recorded.", and the two files are byte for byte equal.
- `PrintMarkCompiler_Revisions_OmittedPart_NoContentsEntryBookmarkOrAnchorAndPagesFollow`
  (`PrintMark-Compiler-OmitEmptyRevisions`): in a project with a contents part, a revisions part, and a body in page
  runs, the omitted part leaves no contents entry and no outline item and the footer of the body counts the pages that
  remain ("Page 1 of 1"), while the same project with one revision lists the part, has three pages, and counts "Page
  1 of 2" and "Page 2 of 2".
- `PrintMarkCompiler_Revisions_OmittedPart_PartIndexClosesTheGapAndItsRestartIsOmittedWithIt`
  (`PrintMark-Compiler-OmitEmptyRevisions`): in a project of two parts, a revisions part with `restart: true` and
  `show-empty: false`, and a body, all in one page run, with a header that prints `{part.index}`, the part identifier,
  and the page label, the omitted part leaves the body as part 3 on page label 3 (the index closes the gap and the
  restart is omitted with the part, so the run's numbering goes on), while the same project with one revision has the
  revisions part as part 3 with label 1 (its restart applies) and the body as part 4 with label 2.
- `PrintMarkCompiler_Revisions_ShowEmptyFalse_ManyRevisions_ContinueOverPagesWithTheHeader`
  (`PrintMark-Compiler-OmitEmptyRevisions`): 80 revisions with `show-empty: false` continue over several pages and the
  table repeats its header on each of them, as without the key.
- `PrintMarkCompiler_GeneratedParts_SignatoriesTitle_SplitsSpansAndReportsUnknownClass`: the heading of a signatories
  part is a single text run for a title without a marker, a `Span` of the class followed by plain text for
  `[Sign]{.label} off`, and the title of the theme when the part has none; compiled, a defined class is not reported
  and the heading reads "Sign off" without the markers, and an undefined class is one `PM0036` warning that names the
  part (`part:sign`) and has no line while the text is drawn plain.
- `PrintMarkCompiler_GeneratedParts_Titles_NameTheirStyleAndStayLevelOne` (`PrintMark-Compiler-GeneratedTitleStyle`):
  the heading of a revisions part names `revisions-title` and that of a signatories part names `signatories-title`, both
  are level-1 headings with the source name of their part (`part:rev`, `part:sign`), and a heading of the parser names
  no style.
- `PrintMarkCompiler_GeneratedParts_RevisionColumnAlign_UnsetIsDefaultAndStatedIsKept`
  (`PrintMark-Compiler-RevisionColumnAlign`): the table of a revisions part has the stated alignment for a column that
  states `right` or `left` and the default alignment for a column that states none, and every column has the default
  alignment with the built-in theme.

#### Diagnostics and accessibility

- `PrintMarkCompiler_Diagnostic_Construction_CarriesFieldsAndHasValueEquality`: fields are readable; equal values are
  equal and a different line is not.
- `PrintMarkCompiler_Diagnostic_InvalidCodeSourceOrLine_IsRejected`: a code that is not `PM` and four digits, an empty
  or white-space source, and a line below 1 are rejected when the diagnostic is created and when a property is changed
  with a `with` expression; a null source and a null line are valid.
- `PrintMarkCompiler_DiagnosticCodes_AllCodes_AreWellFormedAndUnique`: one document for each kind of problem that a
  caller can cause (table, image, HTML block, inline HTML, an unused footnote definition, unsupported link, nesting
  beyond the limit, an unencodable character, and no content) is compiled; each reports exactly its own code, every code
  has the shape `PM` and four digits, and no two kinds share a code. (The codes `PM0010` and `PM0011` cannot be caused
  through the public API; the renderer's and the accessibility check's own tests cover them.)
- `DiagnosticCatalog_PublicSurface_IsPublic` (`PrintMark-Compiler-DiagnosticCodesPublic`): `DiagnosticCodes`,
  `DiagnosticInfo`, and `DiagnosticCatalog` are public, the two static classes are abstract and sealed, and no constant
  of `DiagnosticCodes` is hidden from callers (the public constants are all the constants, and as many as the catalog
  entries).
- `DiagnosticCatalog_ReleasedCodes_AreNeverRenumberedRenamedOrReclassified`
  (`PrintMark-Compiler-DiagnosticCodesPublic`): a table written out in the test lists every code released through 0.2.0
  with the name of its constant and its default severity; the catalog starts with exactly those entries, and a code that
  a later release adds sorts after them. A renumbered, renamed, reclassified, or removed code fails the test; a new code
  is appended to the table on purpose.
- `DiagnosticCatalog_All_EntriesAreWellFormed` (`PrintMark-Compiler-DiagnosticCodesPublic`): each entry names the
  constant that holds its code, has a one-line summary of at most 100 characters and a defined severity, and is
  retired exactly when its constant is marked obsolete (only `PM0008`).
- `DiagnosticCatalog_All_ListsExactlyTheConstantsOfDiagnosticCodes` (`PrintMark-Compiler-DiagnosticCatalog`): the pairs
  of name and code of the entries equal those of the constants read by reflection, in both directions, each code
  appears once, and every code has the shape `PM` and four digits.
- `DiagnosticCatalog_All_IsOrderedAndReadOnly` (`PrintMark-Compiler-DiagnosticCatalog`): the entries are in ordinal
  order of the code, the list is read-only (adding to it through the collection interface throws
  `NotSupportedException`), and every read returns the same list.
- `DiagnosticCatalog_Find_KnownAndUnknownCodes` (`PrintMark-Compiler-DiagnosticCatalog`): a known code gives its entry
  (the same object that the list holds); an unknown code, a code in lower case, an empty code, and null give nothing and
  never throw; `Contains` agrees.
- `DiagnosticCatalog_EscalatesInStrict_AgreesWithTheLayoutStrictStep` (`PrintMark-Compiler-DiagnosticCatalog`): a
  warning of every code is given to the strict step of the layout stage, and each code that the step makes an error has
  the flag in its entry; no note has the flag.
- `DiagnosticCatalog_OutputLooksLikeTemplate_IsAWarningThatStrictDoesNotEscalate`
  (`PrintMark-Compiler-DiagnosticCatalog`): `PM0054` (the code that the tool reports, added in 0.3.0) is the fifth
  entry from the end, is not among the codes released through 0.2.0, is a Warning, does not escalate in strict mode, and
  is not retired.
- `DiagnosticCatalog_TextCodes_AreTheWarningAndTheNoteAfterTheHint` (`PrintMark-Compiler-DiagnosticCatalog`): `PM0055`
  (`TextNotUtf8`, a Warning that escalates in strict mode) and `PM0056` (`TextConverted`, an Info that never escalates)
  are the fourth and third entries from the end, are not among the codes released through 0.2.0, and are not retired.
- `DiagnosticCatalog_SeverityOverrideRefused_IsAnInfoThatStrictDoesNotEscalateAtTheEnd`
  (`PrintMark-Compiler-DiagnosticCatalog`): `PM0057` (`SeverityOverrideRefused`, added in 0.3.0) is the entry before the
  last, an Info that never escalates (the code that was kept already fails a strict build, and the note must not add a
  second failure), is not among the codes released through 0.2.0, and is not retired.
- `DiagnosticCatalog_AttachmentProblem_IsAnErrorAtTheEnd` (`PrintMark-Compiler-AttachmentProblemCode` and
  `PrintMark-Compiler-DiagnosticCatalog`): `PM0058` (`AttachmentProblem`, added in 0.3.0) is the third entry from the
  end, an Error (strict mode has nothing to raise), is not among the codes released through 0.2.0, and is not retired.
- `DiagnosticCatalog_PropertyCodes_AreTheLastTwoEntries` (`PrintMark-Compiler-CustomPropertyCodes` and
  `PrintMark-Compiler-DiagnosticCatalog`): `PM0059` (`PropertyProblem`, an Error that strict mode has nothing to raise)
  and `PM0060` (`PropertyNotInInfo`, a Warning that strict mode escalates) are the last two entries, are not among the
  codes released through 0.2.0, and are not retired, and the catalog has seven entries more than the released table (57
  in all).
- `DiagnosticCatalog_EmittedCodes_AreAllInTheCatalog` and
  `DiagnosticCatalog_EmittedCodes_OfAStrictProject_AreAllInTheCatalog` (`PrintMark-Compiler-DiagnosticCodesEmitted`):
  twelve documents that cause problems in the parser, the layout, the navigation, and the renderer (with PDF/A on), and
  a strict project with an unknown key and a field that has no value, are compiled; at least eight kinds of problem
  are reported, and every code that is reported, in the load and in the compilation, is in the catalog.
- `SeverityPolicy_Apply_NamedCode_GetsTheAskedSeverityAndKeepsTheOtherFields` (`PrintMark-Compiler-SeverityPolicy`; six
  rows): a diagnostic of the named code is given each of the other two severities from each of the three, in the
  compile stages; the result equals the original with only `Severity` changed, so the code, message, source, and line
  are unchanged.
- `SeverityPolicy_Apply_OtherCodes_StayAsReportedInTheSameOrder` (`PrintMark-Compiler-SeverityPolicy`): four diagnostics
  of three codes, of which one code is named; the others are the same values, both diagnostics of the named code change,
  and the order holds.
- `SeverityPolicy_Apply_NoOverrides_ReturnsACopyWithTheSameDiagnostics` and `SeverityPolicy_Apply_IsIdempotent`
  (`PrintMark-Compiler-SeverityPolicy`): an empty map gives a new list that the caller can clear without changing the
  input, and applying the same overrides twice gives the result of once.
- `SeverityPolicy_Apply_LoadStage_ErrorIsNeverLowered`,
  `SeverityPolicy_Apply_LoadStage_WarningAndNoteCanBeRaisedToError`, and
  `SeverityPolicy_Apply_CompileStage_ErrorCanBeLowered` (`PrintMark-Compiler-SeverityPolicy`): in the load stage an
  error of a named code stays an error (for an override to warning and to info) while a warning of the same code is
  changed, a warning and a note can be raised to an error, and after the load the same error is lowered.
- `SeverityPolicy_Layered_UpperWinsForTheSameCodeAndNeitherMapChanges` and
  `SeverityPolicy_Layered_EmptySide_GivesTheOtherMap` (`PrintMark-Compiler-SeverityPolicy`): the upper map wins for a
  code that both name, the codes that only one names are kept, neither input changes, and an empty side gives the other
  map itself.
- `SeverityPolicy_Settle_Content_MayOnlyRaise`, `SeverityPolicy_Settle_Host_WinsOverContentAndDecidesTheNote`,
  `SeverityPolicy_Settle_LoadStage_ContentOnlyRaisesWithAndWithoutStrict`, and
  `SeverityPolicy_Settle_LoadStage_ContentRaiseIsApplied` (`PrintMark-Compiler-SeverityPolicy`): the content map tries
  to lower two errors and a warning and raises another warning: the errors and the first warning stay, the raise is
  applied, and one note `PM0057` for each refused code comes last ("PM0006 to info, but it stays error", "PM0035 to
  info, but it stays warning"); a code of the host map gets the host's level over the content, the other code stays, and
  the note has the level that the host gave `PM0057`; in the load stage strict mode is applied to the natural severities
  by the given function, the content cannot lower the warning (it stays a warning without strict mode and an error with
  it) or the error of the load (the note says it is never lowered), and the host's own map lowers the warning and never
  the error; a raise to an error and a "raise" to the same level are applied with no note.
- `PrintMarkCompiler_SeverityOverrides_PlainSources_RaiseAndLowerTheNamedCode`,
  `PrintMarkCompiler_SeverityOverrides_RaisedCode_StillAppliesTheFallback`, and
  `PrintMarkCompiler_SeverityOverrides_ActOnEveryDiagnosticOfTheCodeOnly` (`PrintMark-Compiler-SeverityOverrides`): a
  character that no font has gives a warning, an error with the option, and a note with the option, the diagnostic
  differs only in its severity, and `Success` follows it; the question mark is still in the text extracted from the file
  when the code is raised to an error; two links that cannot be followed are both changed while the glyph of the same
  document keeps its warning.
- `PrintMarkCompiler_SeverityOverrides_StrictProject_OverrideLowersWhatStrictRaised`,
  `PrintMarkCompiler_SeverityOverrides_StrictProject_MissingGlyphWarning_KeepsSuccessAndOthersFollowStrict`, and
  `PrintMarkCompiler_SeverityOverrides_StrictProject_OverrideRaisesWhatStrictLeavesAWarning`
  (`PrintMark-Compiler-SeverityOverrides`): in a strict project a link that cannot be followed is an error, a warning
  when the overrides of the project or the options lower it, and the result is then successful; a missing glyph lowered
  to a warning keeps the result successful while a link in the same document still follows strict mode; a table of forty
  columns (PM0027) stays a warning in a strict project, is an error when named, and a note when lowered in a project
  that is not strict.
- `PrintMarkCompiler_SeverityOverrides_Layers_LastLayerThatNamesTheCodeWins`,
  `PrintMarkCompiler_SeverityOverrides_LoadedProject_AppliesItsOverridesToTheCompilation`, and
  `PrintMarkCompiler_SeverityOverrides_CompileOptions_RaiseAWarningOfTheLoad` (`PrintMark-Compiler-SeverityOverrides`):
  the project file says info, the overrides of the project say warning, the options say error, and the diagnostic is in
  turn info, warning, and error; overrides that were given when the project was loaded apply to the compilation by a
  compiler that has none; an option that raises a warning of the load (an unknown key) to an error makes the result
  unsuccessful although the project had no errors and was compiled.
- `PrintMarkCompiler_SeverityRaiseOnly_ProjectFileLowering_KeepsTheLevel` (`PrintMark-Compiler-SeverityOverrides`; four
  rows, a file that is strict by its own `strict: true` or not, with and without the host's strict mode): the
  reproduction of the review: a project whose `severity` key lowers `PM0006` to information compiles with the broken
  link still an error (a warning when no strict mode is on, with a successful result), and exactly one `PM0057` note at
  `printmark.yaml` that says `sets PM0006 to info, but it stays <level>`.
- `PrintMarkCompiler_SeverityRaiseOnly_ProjectFileRaising_WithAndWithoutOwnStrict_Raises`: the file raises a table that
  is too narrow (`PM0027`, left a warning by strict mode) to an error next to its own `strict: true`, and raises the
  broken link to an error without strict mode, with no note.
- `PrintMarkCompiler_SeverityRaiseOnly_HostOverride_LowersAndNothingIsRefused` (two rows, with and without the host's
  strict mode): the `ProjectOverrides` of the load (warning) and the `CompileOptions` of a compiler that compiles the
  project (information) lower the code whatever the file says, the result is successful, and no note is made.
- `PrintMarkCompiler_SeverityRaiseOnly_ProjectFileRaisingUnderHostStrict_Raises` and
  `PrintMarkCompiler_SeverityRaiseOnly_CodeThatStrictLeavesAWarning_StaysAWarning`: under the host's strict mode the
  file raises the table that is too narrow to an error with no note, and cannot lower it to information (it stays a
  warning, the result is successful, and one note is made), and the same file cannot lower it without the host's strict
  mode either.
- `PrintMarkCompiler_SeverityOverrides_AreCopiedWhenSet`,
  `PrintMarkCompiler_SeverityOverrides_SharedCompiler_GivesTheSameResultOnEveryThread`, and
  `PrintMarkCompiler_SeverityOverrides_Default_ChangesNothing` (`PrintMark-Compiler-SeverityOverrides`): changing the
  caller's dictionary after the options and the compiler were made has no effect; eight threads that share one compiler
  get equal diagnostics; no override gives the diagnostics of a compiler without the option.
- `PrintMarkCompiler_SeverityOverrides_UndefinedCode_ThrowsWhenTheCompilerIsCreated`,
  `PrintMarkCompiler_SeverityOverrides_UndefinedSeverity_Throws`,
  `PrintMarkCompiler_SeverityOverrides_NullDictionary_Throws`, and
  `PrintMarkProject_Load_UndefinedSeverityOverrideCode_Throws` (`PrintMark-Compiler-SeverityOverridesChecked`): the
  constructor refuses `PM9999` with an `ArgumentException` that names `options` and the code, refuses an undefined
  severity, the two properties refuse a null dictionary, and `Load` and `LoadFiles` refuse a code that is not defined.
- `SeverityPolicy_Validated_UndefinedCode_IsRefused`, `SeverityPolicy_Validated_ValidMap_IsACopyWithEveryEntry`, and
  `SeverityPolicy_Validated_RetiredCode_IsAccepted` (`PrintMark-Compiler-SeverityOverridesChecked`): `PM9999`, a code
  that was never issued, lower case, a short form, and the empty text are refused with the parameter name, an undefined
  severity and a null map are refused, the retired `PM0008` is accepted, and the copy has every entry and does not
  follow later changes. `SeverityPolicy_IsWellFormedCode_AcceptsOnlyPmAndFourDigits` and
  `SeverityPolicy_TryParseLevel_AcceptsOnlyTheThreeWords` pin the two checks that the project file reads with.
- `PrintMarkCompiler_CompileResult_Success_IsFalseOnlyForErrors`: notes and warnings do not fail a compilation, an error
  does.
- `PrintMarkCompiler_CompileResult_Construction_ValidatesAndCopiesDiagnostics`: a result keeps its own copy of the
  diagnostics when the caller's list changes, and rejects a null list, a null entry, and a page count below one.
- `PrintMarkCompiler_Compile_Diagnostics_AreInStageOrder`: a parser diagnostic (with its source name and line) comes
  before a layout diagnostic.
- `PrintMarkCompiler_Compile_NoContent_ReportsNoteAndWritesOnePage`: an empty source gives one page and the note
  `PM0009`.
- `PrintMarkCompiler_CheckAccessibility_Findings_AreWarnings`: a compiled document gives no finding; a PDF file without
  tags, title, or language gives warnings with the accessibility code; null is rejected.
- `PrintMarkCompiler_CheckAccessibility_TableFinding_NamesSourceAndLineOfTheTable` and
  `PrintMarkCompiler_CheckAccessibility_SeveralTableFindings_TakePlacesInOrder`
  (`PrintMark-Compiler-AccessibilityTableLocation`): a rendered file with a table whose rows differ gives a `PM0011`
  warning with the checker text unchanged and the source file and line of the table; two such tables give two findings
  with their places in the order of the file.
- `PrintMarkCompiler_CheckAccessibility_TableListThatDoesNotMatch_LeavesFindingsUnlocated` and
  `PrintMarkCompiler_CheckAccessibility_UnknownTableSourceAndDocumentFindings_StayUnlocated`
  (`PrintMark-Compiler-AccessibilityTableLocation`): without a list, with an empty list, or with a list whose count
  differs from the findings (more than one table) the findings have no place; one listed table is the place of every
  table finding; a table without a file name or line is not named; the findings about a file without tags, title, or
  language never get a place.

#### Determinism

- `PrintMarkCompiler_Compile_ConcurrentCalls_GiveIdenticalOutput`: eight parallel compilations with one compiler give
  the same bytes.
- `PrintMarkCompiler_CompileProject_ConcurrentCompilesOfOneProject_GiveIdenticalBytes`: a project that is loaded and
  compiled from twenty-four threads at once (twelve at a time) with a picture used twice, a vector SVG, an SVG drawn as
  pixels, a Mermaid, a Vega-Lite, and a PlantUML diagram, and two layer images (one with a path written literally, one
  read when the page is laid out from a constant of the theme) gives, for every compilation, the bytes and the
  diagnostics of a compilation of a second copy of the project that ran alone, through a trusted scope and through a
  contained scope (in both, the diagrams are vector drawings). The compilations start with no picture cached, which is
  when the caches are written; the test failed in each run of an experiment in which the library of the project was
  shared.
- `PrintMarkCompiler_Compile_CreationDate_IsOnlyWrittenWhenGiven`: no dates without the option; the given date in the
  file when given. The one exception is the fixed date of PDF/A and attachments, a constant and never a value of the
  clock (`PrintMarkCompiler_Compile_PdfAWithoutDate_RecordsTheFixedDateNeverTheClock`, see *Projects and options*).
  Identical bytes are promised per runtime, and across runtimes without compression: the scenarios run on each target
  framework, so each runtime proves its own identity, and the pinned digest of the system verification
  (`PrintMarkLibrary_Determinism_FixedFixture_MatchesPinnedDigest`) proves the identity across runtimes and operating
  systems for an uncompressed file.

#### Modification date and document identifier (`PrintMarkCompilerDeterminismTests.cs`)

- `PrintMarkCompiler_Compile_ModificationDate_IsWrittenToInfoAndXmp` (`PrintMark-Compiler-ModificationDate`): a creation
  date with a positive offset and a modification date with a negative offset are in the information dictionary and the
  XMP metadata with their own values and offsets.
- `PrintMarkCompiler_Compile_ModificationDate_DefaultsToCreationAndCanStandAlone`: without a modification date the
  creation date is written as the modification date in both places; a modification date without a creation date is
  written alone, and the file has no creation date.
- `PrintMarkCompiler_Compile_PdfAWithBothDatesAndId_HasNoPdfAFinding`: with PDF/A-3b, both dates (the modification date
  with a fraction of a second, which is cut to the whole second), and an identifier, the PDF/A checker has no finding
  and the two places agree.
- `PrintMarkCompiler_Compile_DocumentId_SetsThePermanentPartAndLeavesTheChangingPart` (`PrintMark-Compiler-DocumentId`):
  the first part of the `/ID` of the trailer is the identifier (upper and lower case give the same file); the second
  part is the same for the same content and another for other content.
- `PrintMarkCompiler_Compile_NoDocumentId_IsDerivedFromTheContent`: without the option both parts come from the content
  (the same content gives the same identifier, other content another), and setting the option changes the first part
  only.
- `PrintMarkCompiler_New_InvalidDocumentId_ThrowsArgumentException`: an empty text, too short, too long, a
  non-hexadecimal digit, an inner space, and a leading space are refused when the compiler is created, with the
  parameter name `options` and a message with "32 hexadecimal digits".
- `PrintMarkCompiler_CompileProject_DatesAndDocumentId_AreWrittenAndRepeatable`: a loaded project compiled twice by a
  compiler with both dates and an identifier gives the same bytes and has all three values.

#### Typed sources (`PrintMarkCompilerTypedSourcesTests.cs`)

- `PrintMarkCompiler_Compile_IncludeFence_IsReadThroughTheResolverAndItsLimits` (`PrintMark-Compiler-TypedSources`): two
  fences include a small file and a file over the limit of the options from a `MemoryResources`; the small one is shown,
  the other is a `PM0053` warning at the line of its fence that names the file, and its text is in no page.
- `PrintMarkCompiler_Compile_TypedSources_AreListingAndFigureBlocks`: a Markdown source, a source with listing content
  (whose text starts with `---`), and a source with figure content compile with nothing above information, with the
  numbered caption "Listing 1: Config", the text of the listing (not metadata), and "Figure 1: Flow".
- `PrintMarkCompiler_Compile_AttachSources_EmbedsListingTextAndNoPicture`: with PDF/A-3 and `AttachSources`, the
  Markdown and the code file are embedded (the code with its original text and line endings and the description "Listing
  source", the Markdown with "Markdown source") and the picture source is not.

#### In-memory attachments (`AttachmentSourceTests.cs`, `PrintMarkCompilerAttachmentTests.cs`, and `PrintMarkLibraryAttachmentsTests.cs`)

The files that a host holds in memory (`CompileOptions.Attachments`) are tested in memory without a scope, except for
the factory that reads a file, which uses a scratch folder. The compilations use `CompressStreams = false` and a given
creation date, so that the bytes can be compared, and the embedded files are read back from the PDF file by PdfKit
(`PdfReadback`); the order is read from the `/AF` array of the catalog, because the name tree that `EmbeddedFiles` lists
is sorted by name.

- `AttachmentSource_*` (`PrintMark-Compiler-AttachmentSourceType`): a name that is null, empty, or white space is
  refused; the constructor copies the bytes (changing the array afterwards, also a segment of a larger array, changes
  nothing); the defaults are no media type, no description, and `Supplement`; an undefined relationship throws
  `ArgumentOutOfRangeException` and every defined one is kept; `FromStream` reads from the current position to the end,
  leaves the stream open, and refuses an unreadable stream and null arguments; `FromFile` reads through the scope, names
  the source by the file name unless a name is given, lets a refusal of the scope and a missing file propagate, and
  keeps the identity of the file so that an output path that is the file is refused and the file is left as it was;
  `CompileOptions_Attachments_NullListNullEntryAndCopy_AreChecked` proves that a null list and a null entry are refused
  and that changing the list afterwards has no effect.
- `AttachmentFile_IsValidMediaType_*` and `AttachmentFile_NormalizeMediaType_WritesLowerCase` (the media type rule of
  the ProjectFile unit, `PrintMark-ProjectFile-AttachmentMediaType`, verified in `project/project-file.md`) decide what
  `CompileOptions.Attachments` accepts as a media type.
- `PrintMarkCompiler_Compile_Attachments_EmbedsEachWithNameMediaTypeDescriptionRelationshipAndBytes`
  (`PrintMark-Compiler-AttachmentSources`): one entry of every relationship, a name with a non-ASCII letter, empty
  content, and binary content with NUL bytes are embedded with the name, media type, description, relationship, and
  exact bytes, a valid checksum, and the given date as creation and modification date.
  `_MediaTypeFromTheExtensionWhenNotGiven` takes `application/json` from the name and `application/octet-stream` for an
  unknown extension; `_MediaTypeIsWrittenInLowerCase` gives the same bytes for a type in capitals and in lower case;
  `_BackslashInName_BecomesASlash`; `_ProjectCompile_AppliesTheListToo` is the guard against a field that the merge of
  the options with a project leaves out.
- `PrintMarkCompiler_Compile_Attachments_Order_SourcesThenProjectThenList`, `_AttachSourcesFalse_StillEmbedsTheList`,
  `_DuplicateOfASource_TheSourceKeepsTheName`, and `_DuplicateOfAProjectAttachment_TheProjectKeepsTheName`
  (`PrintMark-Compiler-AttachmentSourcesOrder`): a project that attaches its source and a file, and a list whose names
  sort after and before them, give the order source, project file, list entries in list order; the list is embedded with
  `AttachSources = false`; an entry with the name of a source or of a file of the project is left out with `PM0058`
  that says what holds the name, and the project attachment keeps its bytes (and no `PM0032` is reported).
- `PrintMarkCompiler_Compile_Attachments_InvalidMediaType_*`, `_InvalidName_LeftOutWithPM0058` (ten names: rooted, a
  backslash root, a drive, `..` at the start and inside, `.`, an empty part, a trailing slash, a colon, a control
  character), `_DuplicateNameInTheList_TheSecondIsLeftOut` (a backslash spelling is the same name), and
  `_SeverityOverrideOfPM0058ToWarning_SucceedsAndTheEntryStaysOut` (`PrintMark-Compiler-AttachmentSourcesInvalid`): the
  entry is left out, `PM0058` is an Error whose source is the name as given, the other entries and the page are
  produced, the result is not successful, and a host that sets the code to Warning gets a successful result.
- `PrintMarkCompiler_Compile_Attachments_NoDate_RecordsTheFixedDateWithPM0033`, `_MetadataDate_IsUsed`,
  `_PdfANone_AttachmentIsDatedAndTheDocumentHasNoCreationDate`, `_IsByteIdenticalForEqualContentFromDifferentArrays`,
  and `_ParallelCompiles_GiveTheSameBytes` (`PrintMark-Compiler-AttachmentSourcesDeterministic`): no date gives
  1970-01-01 and one `PM0033` note; the date of the front matter is used without a note; with no PDF/A the attachment
  is dated but the document records no creation date; equal content in two arrays gives equal bytes; no list gives the
  bytes of a compilation that never had the option; eight compilations of one compiler on four threads give equal
  bytes.
- `PrintMarkLibrary_InMemoryAttachments_JsonRecordBesideThePdf_IsPdfA3AndPdfUaValid`
  (`PrintMark-Lib-InMemoryAttachments`; a theory over `a3a`, `a3b`, and `a3u`): a JSON record with the relationship
  `Data` is embedded, read back with its bytes, description, checksum, and date, named in `/AF`, the XMP identification
  is PDF/A-3 of the level, the PDF/A checker and the accessibility checker find nothing, and no diagnostic above
  information is reported (so neither `PM0034` nor `PM0011`). The veraPDF step of the build validates the PDF/A-3 sample
  projects that the tool compiles (among them the build notes, which embed attachments through the same renderer), but
  the tool has no in-memory route, so this test asserts the checks that the library runs itself.
  `_OutputIsByteIdenticalAcrossRuns`, `_NoAttachments_OutputIsUnchanged`, and `_BadEntry_IsReportedAndTheFileStaysValid`
  prove the identical bytes of two runs with equal records made apart, that an empty list changes no byte, and that a
  duplicate and a rooted name give two `PM0058` errors while the file has the one good entry and no finding.

#### Custom properties (`PrintMarkCompilerCustomPropertiesTests.cs` and `PrintMarkLibraryCustomPropertiesTests.cs`)

The custom properties (issue #125) are read back from the finished file with the PDF library (`FindXmpProperty`,
`GetXmpProperties`, and `Info.GetCustomEntries`), never from the compiler, so a test passes only when a reader of the
file sees the fact. The reading and checking rules have their own unit tests (unit DocumentMetadata); the tests here
prove the wiring of the compiler, the options, the diagnostics, and the system behavior.

- `PrintMarkCompiler_Compile_FrontMatterProperties_AreWrittenToXmpOnly` and
  `PrintMarkCompiler_Compile_InfoTrue_CopiesTheFactsToTheInformationDictionary` (`PrintMark-Compiler-CustomProperties`):
  the facts of the front matter of plain sources are in XMP under the default namespace (a template expands to the
  document number) and not in the information dictionary, and `info: true` copies them with the standard entries
  unchanged.
- `PrintMarkCompiler_CompileProject_ProjectMetadataAndFrontMatter_MergeByNameWithTheProjectWinning`: the metadata of a
  project is above the front matter of its file, and a path of `ProjectOverrides.Meta` is above both.
- `PrintMarkCompiler_Compile_HostProperties_WinOverFrontMatterAndProjectMetadata`,
  `PrintMarkCompiler_Compile_HostValues_AreLiteralAndContentValuesExpand`,
  `PrintMarkCompiler_Compile_HostNamespaceAndPrefix_ChangeTheAddress`, and
  `PrintMarkCompiler_Compile_CustomPropertiesInInfo_BeatsTheContent`: the host wins fact by fact, over plain sources and
  a project, its values are literal, and its namespace, prefix, and copy win over the block (the prefix is seen in the
  packet, and the facts are not found at the old address).
- `PrintMarkCompiler_CompileProject_DocNumberFact_EqualsTheVisibleHeaderField` and
  `PrintMarkCompiler_Compile_BodyTextThatImitatesAFact_DoesNotChangeTheProperty`: a fact that expands `{docnumber}`
  equals the text that the running header shows, and text or a code block in the body that looks like a fact changes
  nothing.
- `PrintMarkCompiler_Compile_Properties_GiveIdenticalBytesWhateverTheOrder` and
  `PrintMarkCompiler_Compile_NoProperties_OutputIsUnchanged`: two compiles, a front matter with its facts in another
  order, and a host dictionary filled in another order give the same bytes; an empty block changes no byte.
- `PrintMarkCompiler_CustomProperties_NullAndLaterChanges_AreHandled`: a null dictionary, a null name, and a null value
  are refused when the option is set, and a change of the source dictionary afterwards has no effect.
- `PrintMarkCompiler_CompileProject_PdfA3WithProperties_HasNoFindingsInStrictMode`
  (`PrintMark-Compiler-CustomPropertiesPdfA`): each PDF/A-3 level with facts (with and without the copy) in a strict
  project reports nothing above information and no `PM0034`, and passes the PDF/A and accessibility checkers.
- `PrintMarkCompiler_Compile_InvalidFact_ReportsPM0059AtTheKeyAndKeepsTheRest`,
  `PrintMarkCompiler_Compile_SeverityOverride_LowersPM0059ButTheFactStaysOut`,
  `PrintMarkCompiler_Compile_InvalidHostName_ReportsPM0059WithoutAFile`,
  `PrintMarkCompiler_Compile_InvalidNamespace_WritesNoFactAndReportsPM0059`, and
  `PrintMarkCompiler_Compile_StandardInfoKey_ReportsPM0060AndStrictMakesItAnError`
  (`PrintMark-Compiler-CustomPropertyCodes`): the error at the file and line of the key (`a.md`, line 6) that fails the
  result while the PDF file keeps the other facts; a severity override that makes it a warning while the fact stays out;
  the host error without a file that reserves the name; a namespace that is not usable writes nothing; and `PM0060` for
  a standard key at the file and line of the key, a warning that a strict project makes an error.
- `PrintMarkLibrary_CustomProperties_FrontMatterFacts_AreReadBackExactlyFromXmp`,
  `_HostFactsAlsoInInfo_AreReadBackFromBothPlaces`, `_PdfA3EachLevel_IsValid` (`PrintMark-Lib-CustomPropertiesPdfA`),
  `_SignedOutput_KeepsTheFacts`, `_SameInput_GivesIdenticalBytesAndNoFactsChangeNothing`, and
  `_InvalidFact_FailsTheResultWithTheLocation` (`PrintMark-Lib-CustomProperties`): the scenario end to end through the
  public API. The signed output test signs the file with a self-signed certificate (`PdfDocumentSigner`), verifies the
  signature (intact, covering the whole file) and reads the facts back from the signed file. PDF/A-1, PDF/A-2, and
  PDF/A-4 cannot be written by the library (`PdfALevel` is PDF/A-3 only), so they are covered at the level of the PDF
  library (unit Shared PdfKit) and through `PdfRenderer.AllowsCustomInfo`.

#### Host fallback fonts (`FontSourceTests.cs`, `PrintMarkCompilerHostFallbackFontTests.cs`, and `PrintMarkLibraryHostFallbackFontsTests.cs`)

The fonts that a host holds in memory (`CompileOptions.FallbackFonts`) are tested with fixture fonts and without any
installed font: most compilations give a face source that throws when asked (`SystemFaceSource`), so a test that
consults an installed font fails. The content of every compilation is in memory (no scope) except the tests that prove
the split between the content scope and the host (a scratch folder with a contained scope and a host scope) and the
factory that reads a file. The fixtures are the ones of `Fixtures/Fonts` (see *FontLibrary Verification*); the CJK font
is `PrintMarkTestCjk-Regular.ttf`, 3,880 bytes, a 14-character subset of Noto Sans JP under the SIL Open Font License
1.1 (the license and the reserved-name notice are in `OFL-LICENSE.txt` of the same folder, and the provenance and the
regeneration script in its `README.md`); no new binary is added. The theme route is the one that existed before
(`typography.fallback-fonts`, read through the content scope, requirement `PrintMark-Lib-ThemeFallbackFonts` with
`PrintMarkLibrary_FallbackFonts_*` and `PrintMarkCompiler_ThemeFallbackFonts_*`), which runs a strict project through a
`Scope` (FileScope) and is unchanged; the host tests below repeat its proofs for the host route and add the proof that
the two routes are separate.

- `FontSource_*` and `CompileOptions_FallbackFonts_NullListNullEntryAndCopy_AreChecked`
  (`PrintMark-Compiler-FontSourceType`): a name that is null, empty, or white space is refused; the constructor copies
  the bytes (also a segment of a larger array) and accepts empty content (the compilation reports it); `FromStream`
  reads from the current position to the end, leaves the stream open, and refuses an unreadable stream and null
  arguments; `FromFile` reads through the scope, names the source by the path, lets a refusal of the scope and a missing
  file propagate, and keeps the identity of the file so that an output path that is the file is refused and the file is
  left as it was; a null list and a null entry of the option are refused and changing the list afterwards has no effect.
- `PrintMarkLibrary_HostFallbackFonts_AcceptanceText_IsCleanAndLatinKeepsStyleFont`,
  `PrintMarkCompiler_HostFallbackFonts_ProjectCompile_AppliesTheFontsToo`,
  `_ProjectFontsAreNotChanged_ByACompilationWithHostFonts`, `_HostFontIsNotReadByTheContentScope`,
  `_BadFontDoesNotThrow_AndTheContentResolverIsNeverAsked`,
  `PrintMarkLibrary_HostFallbackFonts_HostFontIsNotSelectableByName`, `_EveryPlaceThatDrawsText_UsesTheHostFont`, and
  `_WithoutSystemFonts_NeverConsultsTheInstalledFonts` (`PrintMark-Compiler-HostFallbackFonts`): plain sources with a
  host CJK font, no theme, no resolver for fonts, and no installed font draw the text "Japanese", the three ideographs
  U+65E5 U+672C U+8A9E, "and Chinese", and the two ideographs U+4E2D U+6587 (given here by code point, because the
  documentation theme has no CJK font) with no diagnostic above information, the text of the file has the ideographs
  (the text mapping is right), the Latin letters are Liberation Sans and the ideographs one font named after the host
  font, and the embedded subset of every font holds what is drawn; a strict project with the option is clean and a
  project with a font that cannot be used reports it (the guard against a field that the merge of the options with a
  project leaves out); a project that the compiler compiles with and without host fonts has its own fonts unchanged (the
  second compilation reports the characters again); a theme font outside the roots of the content scope is refused as
  `PM0018` while the same bytes given by the host are not read through the scope and draw the characters in the same
  compilation; a resolver that fails when asked is never asked for a host font and a font that cannot be used does not
  make the constructor throw; an SVG that asks for the declared family and for the relabeled family of the host font
  gets a bundled face and the host font is not even embedded; body text, a heading, a table, a list, a quotation, an
  admonition, inline code, a caption, the header and footer of the page template, and the text of an SVG picture all
  draw with the host font with no `PM0038`; and the face source that throws is never asked.
- `PrintMarkCompiler_HostFallbackFonts_ThemeFontsComeFirstThenHostFonts`,
  `_WithSystemFonts_HostFontDrawsWhatItHasAndInstalledFontTheRest`, and
  `PrintMarkLibrary_HostFallbackFonts_BundledText_IsByteIdenticalWithAndWithoutTheOption`
  (`PrintMark-Compiler-HostFallbackFontsOrder`): with a theme font (CJK) and a host font (scripts) an ideograph that
  both have is drawn with the theme font and a Hangul syllable that only the host font has with the host font; with a
  host font and an installed font the installed font draws only what the host font lacks and is reported once (`PM0046`)
  for that character alone; Latin text with a check mark and an accented letter gives the same bytes with and without
  the option.
- `PrintMarkCompiler_HostFallbackFonts_FontProblems_AreReportedOncePerCompilationAsPM0018` and
  `_UncoveredCharacter_StillPM0035AndNamesTheHostFonts` (`PrintMark-Compiler-HostFallbackFontsDiagnostics`): a font
  whose license forbids embedding, a damaged font, and empty content are each `PM0018` (Error) with the name of the
  font, in the order of the list, once in each of two compilations of one compiler (same bytes), the font that can be
  used still draws, and the character that only the locked font had is `PM0035`; a Hangul syllable that the host font
  lacks is one `PM0035` warning (an error in a strict project) that names the fonts of the compilation and the option.
- `PrintMarkCompiler_HostFallbackFonts_OutputIsDeterministicAndValid` (a theory over no PDF/A, `a3a`, `a3b`, and `a3u`),
  `_ParallelCompiles_SharedFontsGiveTheSameBytes`, and
  `PrintMarkLibrary_HostFallbackFonts_CjkTitleAndBody_IsCleanPdfA3AndPdfUaValid`, `_OutputIsByteIdenticalAcrossRuns`,
  and `_DocumentWithoutTheCharacters_OutputIsUnchanged` (`PrintMark-Compiler-HostFallbackFontsDeterministic` and
  `PrintMark-Lib-HostFallbackFonts`): compiling twice, with a second compiler, and from eight threads of one compiler
  gives the same bytes; no diagnostic above information is reported (so neither `PM0034` nor `PM0011`), the PDF/A
  checker and the accessibility checker find nothing, the characters are in the text of the file including a CJK title
  of the front matter and a heading, and the embedded subsets equal the drawn characters. The veraPDF step of the build
  validates the sample projects that the tool compiles; the tool has no route for host fonts, so these tests assert the
  checks that the library runs itself (the embedding path is the one of the theme fonts, which the tests of the theme
  route prove with the same checks).

#### Other volume (`PrintMarkLibraryCrossVolumeTests.cs`)

A file on another volume than the base folder of the scope is tested on Windows with a `subst` drive (`SubstDrive.cs`):
the document, its include, its pictures, and the data of its chart are in a folder that the drive shows, and the scope
has a base folder in another scratch folder, so the working folder of the scope and the document are on different
volumes. The tests skip, with the reason, where the machine is not Windows, has no `subst` command, or has no free drive
letter; on Linux and macOS every path has a location below the base folder (a mount is a folder), so the case does not
exist there. With FileScope 0.4.0 the same tests fail: every file of the document is refused with `PM0053` and `PM0024`
(`Path 'X:/docs/inc.txt' is not supported here`), which is the defect that FileScope 0.4.1 fixes (FileScope issue 71).

- `PrintMarkLibrary_CrossVolume_DocumentOnAnotherVolume_RendersIncludeAndImages`
  (`PrintMark-Compiler-FileScopeOtherVolume`): the document is read by its full path on the drive through a contained
  scope that allows the folder of the document; compiled with the same scope as the resolver, the file has the text of
  the include (`include="inc.txt"`), a PNG and an SVG picture as figures with their captions, and the bars of a chart
  whose data is a CSV file next to the document; there is not one diagnostic, and the PDF has the one image object (the
  PNG).
- `_ProjectOnAnotherVolume_RendersIncludeAndImages`: the same with a project file on the drive that lists the document;
  the project loads without an error and the result is the same.
- `_FromResource_AnchoredLocationNamesTheSourceAndRendersIncludeAndImages`: `MarkdownSource.FromResource` reads the
  document through the scope; the location that the scope gives the resource is anchored, so the source is named
  `X:/docs/a.md` (the drive, forward slashes) and is not parsed again as a relative location, and the compilation finds
  the include, the pictures, and the chart data next to it with no diagnostic.

#### Text inputs (`TextDecoderTests.cs` and `PrintMarkCompilerTextEncodingTests.cs`)

The decoder (`PrintMark-Compiler-TextDecoder`) is tested directly with bytes, and every kind of input is tested through
the public API with real files in a scratch folder, so that no read site is left to review alone. The build itself is a
check that no read site bypasses the decoder: a direct `StreamReader`, `Scope.ReadAllText`, or `Encoding.GetString` is
an RS0030 error (`src/BannedSymbols.Text.txt`); a probe of each banned call was compiled once to see the error, and
the file was removed.

- `TextDecoder_Decode_*` (`PrintMark-Compiler-TextDecoder`): clean UTF-8 with and without a byte order mark (no mark in
  the text), an empty file, UTF-8 that is valid but was decoded with a code page earlier (not reported), each control
  character below U+0020 (tab, line feed, form feed, and carriage return are text; NUL, SOH, backspace, vertical tab,
  shift out, ESC, and unit separator are faults at their offset; DEL is text), a NUL that stays in the text, a lone
  invalid byte (line, offset with a byte order mark counted, U+FFFD in the text, the code page hint), a character cut
  off at the end, the line count of a carriage return alone, a line feed, and a pair, the file of the issue (UTF-8 with
  a mark, then UTF-16LE: the fault is the first NUL at line 2, byte offset 14, with the UTF-16LE hint), the same with a
  UTF-16LE mark in the middle (the fault is the byte 0xFF), UTF-16 without a mark in both byte orders (the hint names
  the byte order), scattered NUL bytes (the binary hint), ESC (no hint), UTF-16LE, UTF-16BE, UTF-32LE, and UTF-32BE with
  a mark (converted, no fault, the text without the mark, the note), UTF-16 that is not clean (a NUL, an unpaired high
  surrogate, an unpaired low surrogate, and a byte left over), UTF-32 with a value past U+10FFFF, each mark with data
  cut off in the last unit (UTF-32LE, UTF-32BE, UTF-16LE, and UTF-16BE: read in the encoding of the mark, the fault
  names the incomplete unit and its offset), the four bytes of the UTF-32LE mark alone (an empty clean file), the line
  of a fault in UTF-16, the text of the diagnostics (a file and at a given place), and a stream read from its position.
- `PrintMarkCompiler_Compile_FileThatMixesUtf8AndUtf16_WarnsWithFileLineAndOffsetAndStillWritesThePdf`
  (`PrintMark-Compiler-TextSources`): the file of the issue read by `MarkdownSource.FromFile` compiles to a PDF file
  with success, and the one `PM0055` warning names the file, line 2, and the byte offset, with the UTF-16LE hint.
- `PrintMarkCompiler_Compile_NulByteOrInvalidByte_IsReportedAtItsLine`: a NUL byte and a lone invalid byte on line 3 are
  reported at line 3 and byte offset 8 with their reason; only the invalid byte is U+FFFD in the text of the source.
- `PrintMarkCompiler_Compile_WideFileWithAByteOrderMark_IsConvertedWithANote`: UTF-16LE and UTF-16BE files with a mark
  are read correctly (the text of the source is the text written) with the note `PM0056` and no warning; a UTF-8 file
  with a mark has neither.
- `PrintMarkCompiler_Compile_MarkdownSourceFromAResolver_IsCheckedLikeAFile`: `MarkdownSource.FromResource` over a
  `MemoryResources` reports the same warning at the name of the resource.
- `PrintMarkCompiler_Compile_IncludedFileThatIsNotUtf8_IsReportedAtTheFenceAndNamesTheFile`
  (`PrintMark-MarkdownParser-IncludeText`): a fence on line 3 that includes the file of the issue gives the warning at
  the Markdown file and line 3 that names the included file, line 2, and byte offset 14, and the PDF file is made.
- `MarkdownParser_Parse_IncludeFence_ConvertsUtf16AndEscalatesABadFileInStrictMode`: an included UTF-16LE file with a
  mark is shown correctly with a note at its fence, and the bad included file is a warning, and an error when the links
  are strict.
- `PrintMarkProject_Load_MarkdownFileThatIsNotUtf8_IsAWarningAndAnErrorWhenStrict`
  (`PrintMark-ProjectLoader-TextInputs`): a project that lists the file of the issue has a warning, and an error in a
  strict project, at the Markdown file and line 2; the warning project still compiles.
- `PrintMarkProject_Load_TypedFileThatIsNotUtf8_IsReportedAtItsEntry`: a text file with a NUL byte is reported at the
  entry in the project file (line 4) and the message names the file and its own line and offset.
- `PrintMarkProject_Load_YamlFileThatIsNotUtf8_IsReported` (`PrintMark-ThemeLayers-TextInputs`): a metadata file, a
  theme file, and the project file itself with an invalid byte in a comment are each a warning that names the kind of
  file and line 1, and the project has no error.
- `ThemeSource_FromFileAndFromStream_AreDecodedWithTheSameRules` and
  `ThemeSource_FromHostFile_IsDecodedAndStillApplies`: a theme file with an invalid byte is a warning at the name of the
  theme, a UTF-16LE theme with a mark in a stream is converted with a note, and a host theme that is not clean text
  still applies (no error).
- `PrintMarkCompiler_Compile_SeverityOverrides_ApplyToTheTextCodes`: a severity override raises `PM0055` to an error
  (the compilation fails) and `PM0056` to a warning, and lowers `PM0055` to a note that does not fail.

#### Cancellation and progress (`PrintMarkCompilerCancellationTests.cs` and `CompileControlTests.cs`)

Cancellation (the requirements `PrintMark-Compiler-Cancellation-*`):

- `PrintMarkCompiler_Compile_CancelledBeforeStart_ThrowsWithoutAReportAndWritesNothing` (`-Token`, `-BeforeWork`,
  `-NoStreamBytes`, `-NoFile`; one case for each of the six overloads): a token that is cancelled before the call ends
  it with an `OperationCanceledException` before a single report; the stream has length 0, the destination does not
  exist, and the output folder is empty (no temporary file).
- `PrintMarkCompiler_Compile_CancelledAtEachPhase_ThrowsAndWritesNothing` (`-Token`, `-AtPages`, `-BeforeWrite`,
  `-NoStreamBytes`, `-NoFile`, and `PrintMark-Compiler-Progress-CancelFromCallback`; every overload with every phase
  that it reports): a synchronous sink cancels at the first report of `Parsing`, `Layout`, `Pagination`, `Rendering`,
  `Checking`, and (for the four overloads that write) `Writing`; the call throws, the canceling report is the last one,
  no later phase is reported, the stream has length 0, and the destination and any temporary file are absent.
- `PrintMarkCompiler_CompileCore_CancelledAtTheEntryCheck_RunsNothingAfterIt` (`-BeforeWork`; the entry checkpoint): the
  token is live when the call starts and the seam cancels it when the entry check is reached; the call throws and the
  log of checkpoints and reports holds only the entry check, so no report of the parsing and no check of the parser was
  reached. Without the entry check the seam is never called, the token stays live, and the compilation completes.
- `PrintMarkCompiler_CompileCore_LiveToken_ReachesTheEntryCheckBeforeAnyReport` (`-BeforeWork`): the same call with a
  token that is not cancelled logs the entry check first, then the report of the parsing, then the check of the parser
  for its first source, which shows what the canceling test stops.
- `PrintMarkCompiler_Compile_CancelledAtTheFirstPart_LaysOutNoFurtherPart` (`-AtParts`, `-Progress-CancelFromCallback`):
  a project of three parts; the callback cancels at the `Layout` report of part 1; the last report is that one, part 2
  is never announced, and no `Pagination` or `Rendering` report is made.
- `PrintMarkCompiler_Compile_CancelledAtASecondPage_DrawsNoFurtherPage` (`-AtPages`): the callback cancels at the
  `Rendering` report of page 2; two pages were announced and there is no `Checking` or `Writing` report.
- `PrintMarkCompiler_Compile_CancelledWhileADiagramIsDrawn_StopsInsideAndIsNotADiagnostic` (`-NotADiagnostic`,
  `-InDiagrams`): two real Vega-Lite charts through the real CanvasNet whose data files come from a resolver that
  cancels when the first is opened; the compilation ends with the cancellation (not with a `PM0026` diagnostic), the
  second file is never asked for, and no page is placed.
- `PrintMarkCompiler_Compile_CancelledAfterAPicture_ReadsNoFurtherPicture` (`-NotADiagnostic`, `-AtBlocks`): two SVG
  pictures with a paragraph between them; the resolver cancels when the first is read; the second is never read (the
  check at the block boundary) and no page is placed.
- `PrintMarkCompiler_Compile_CancelledAtTheWritingReport_LeavesAnExistingFileUntouched` (`-BeforeWrite`,
  `-NoStreamBytes`, `-ExistingFileUntouched`; the four overloads that write): the callback cancels at the `Writing`
  report, the last point at which the compilation can stop; an existing file holds its old text, is the only entry of
  its folder, and the stream has length 0. That a write which has started completes is a property of the design (the
  write has no token) and is not provoked by a test, because no trigger can land inside the call of the scope.
- `PrintMarkCompiler_Compile_CancelledWhileTheOutputIsAFileThatWasRead_ThrowsCancellationAndLeavesTheFile`
  (`-BeforeOutputRefusal`): the one source file is also the output path; the callback cancels at the first `Layout`
  report; the call ends with the cancellation (not with the `ArgumentException` that the refusal of an output that was
  read throws), no page is placed, the file holds its text, and it is the only entry of its folder.
- `PrintMarkCompiler_Compile_CancelingOneCompilation_LeavesAnotherOfTheSameProjectIntact` (`-Independent`): two
  compilations of one loaded project, one cancelled while the other runs; the cancelled one throws, the other has the
  bytes of an undisturbed compilation, and the project compiles again with the same bytes.

Progress (the requirements `PrintMark-Compiler-Progress-*`):

- `PrintMarkCompiler_Compile_OutputThatWasRead_IsRefusedBeforeTheWritingReport` (`-RefusedOutputNoWriting`): the one
  source file is also the output path; the pipeline runs to the `Checking` report, the call throws
  `ArgumentException`, no `Writing` report is made, and the file is as it was with no other entry in its folder.
- `PrintMarkCompiler_Compile_Progress_ReportsPhasesPartsAndPagesInOrder` (`-Phase`, `-Part`, `-Page`, `-Order`): three
  parts to a file give `Parsing` once, `Layout` for each part with its identifier, number, and count, `Pagination` and
  `Rendering` for each page once and in order with the part of the page and the count of the document, `Checking` once,
  and `Writing` last, with the phases in the order of the enumeration.
- `PrintMarkCompiler_Compile_Progress_ReportsTheWritingOnlyWhenItWrites` (`-Phase`, `-WritingOnlyWhenWriting`; the six
  overloads): the overloads that write end with `Writing`, the byte overloads end with `Checking` and have none.
- `PrintMarkCompiler_Compile_Progress_ForwardReference_RepeatsLayoutAndPaginationButNotRendering` (`-Repeat`): a
  reference to an equation that stands below it makes the layout run again; `Layout` is reported at least twice and
  `Pagination` at least twice for each page, while `Parsing` and `Checking` are reported once and the pages are drawn
  once, in order.
- `PrintMarkCompiler_Compile_Progress_IsSynchronous_ReportsComeInStepWithTheWork` (`-Synchronous`): the sink and the
  resolver write to one log; the `Layout` report comes before the read of the picture, the read comes before the first
  `Pagination` report, and the last report (`Writing`) is already made when the call returns, which a handler that is
  posted to another context could not guarantee. No test asserts the identity of a thread.
- `PrintMarkCompiler_Compile_ProgressAndToken_DoNotChangeTheBytes` (`-NoEffect`): every overload gives the bytes of the
  call without a callback and token.
- `PrintMarkCompiler_Compile_ProgressCallbackThrows_PropagatesAndWritesNothing` (`-CallbackFailure`, `-Synchronous`; the
  six overloads): an exception of the callback ends the compilation as that exception on the calling thread, not as a
  diagnostic, and nothing is written.
- `CompileControl_Advance_CancelledBeforeTheReport_ThrowsWithoutReporting`,
  `CompileControl_Advance_CancelledByTheReport_ThrowsAfterTheReport`,
  `CompileControl_Advance_LiveToken_ReportsInCallOrder`, `CompileControl_Check_ThrowsOnlyWhenCancelled`, and
  `CompileControl_None_ChecksAndAdvancesWithoutEffect` (`-Progress-CancelFromCallback`): the check-report-check
  discipline: a token that is cancelled already stops `Advance` before the report, a callback that cancels is the last
  report that is made and stops it after, a live token reports in call order, and the inert control does nothing.

#### Binary compatibility (`PrintMarkCompilerBinaryCompatibilityTests.cs`)

The requirements `PrintMark-Compiler-BinaryCompatibility-*` are verified without a program that was built against 0.1.x:
the metadata of the library is what such a program binds to, so the tests find each earlier signature by reflection with
the exact types of its parameters (`GetMethod(name, types)`, which is how the runtime finds a method for a call in an
assembly that was built before) and call it through the runtime, and a program of the call shapes of 0.1.x is compiled
with Roslyn against the library to see which overload each call binds to. Nothing is mocked, and every trigger is
deterministic.

- `PrintMarkCompiler_Compile_EarlierSignatures_ExistWithTheirNamesTypesAndDefaults`
  (`-CompileSignatures`): each of the six `Compile` signatures of 0.1.x exists with the return type, the parameter
  names in order, the `out` modifier, and the default (only `outputPath` of `Compile(project, scope, outputPath)` has
  one, `null`) that it had.
- `PrintMarkCompiler_Compile_EarlierOverloads_GiveTheBytesAndTheResultOfTheNewOverloads` (`-CompileBehavior`): the six
  earlier overloads, called through the runtime for a three-part project and for long sources, to a stream, to a file,
  and as bytes, give the bytes of the new overloads with no callback and a live token, and the same page count and
  diagnostics.
- `PrintMarkCompiler_Compile_CallsWrittenForEarlierVersions_BindToTheEarlierOverloads` (`-CompileBinding`): a program
  that holds the call shapes of 0.1.x (`Compile(sources, stream)`, `Compile(project, scope)`,
  `Compile(project, scope, null)`, `Compile(sources, out var bytes)`, and the rest) compiles with no error, so none is
  ambiguous, and each call is bound to the overload of 0.1.x (the parameters of the bound method are compared by name);
  the calls with a callback or a token (`Compile(sources, stream, null, token)`,
  `Compile(project, scope, null, null, token)`) are bound to the new overloads.
- `PrintMarkProject_Load_EarlierSignatures_ExistWithTheirNamesTypesAndDefaults` (`-LoadSignatures`),
  `PrintMarkProject_Load_EarlierOverloads_GiveTheProjectOfTheNewOverloads` (`-LoadBehavior`; for a project that names a
  file that does not exist, so that the diagnostic is compared too), and
  `PrintMarkProject_Load_CallsWrittenForEarlierVersions_BindToTheEarlierOverloads` (`-LoadBinding`): the same three
  proofs for the three overloads of `Load` and `LoadFiles`.

The system test `PrintMarkLibrary_BinaryCompatibility_EarlierOverloads_LoadAndCompileTheSameDocument` is verified in
*PrintMarkLibrary System Verification*. Removing an earlier overload, or changing the name, the type, or the default of
one of its parameters, makes a named test fail (a missing method, a changed default, or a call that no longer binds);
the analyzers of the build also refuse a new overload whose default parameters overlap an earlier one.

Checkpoints were removed one at a time to prove that the named tests depend on them: the report and the check before
each part and before each page of the pagination and of the rendering, the report of the writing in the file overload,
the token that is handed to the options of CanvasNet, the check before each picture and before each image, the check at
the start of every block, the check before the conversion of a source, the group of checks of the loader that follow the
font files, and the five checks that nothing else repeats each make a named test fail: the entry check of the pipeline
(`PrintMarkCompiler_CompileCore_CancelledAtTheEntryCheck_RunsNothingAfterIt`), the check before the parse of each source
(`MarkdownParser_Parse_CancelledAtThePerSourceCheck_ParsesNoFurtherSourceAndReadsNoInclude`), the loader's check before
each part (`ProjectLoader_Load_CancelledAtThePartCheck_ReadsNoFileOfTheNextPart`) and before each file
(`ProjectLoader_Load_CancelledAtTheFileCheck_ReadsNoFurtherFile`), and the check before the document is saved
(`PdfRenderer_Render_CancelledAtTheCheckBeforeTheSave_ReturnsNoBytes`). No checkpoint rests on design review alone.
