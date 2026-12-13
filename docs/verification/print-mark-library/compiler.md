## Compiler Verification

This document describes the unit-level verification strategy for the `Compiler` unit.

### Verification Approach

The unit is verified by unit tests in `PrintMarkCompilerTests.cs` that use the public API (`PrintMarkCompiler`,
`CompileOptions`, `CompileResult`, `MarkdownSource`, `Diagnostic`) and the internal accessibility check, and read the
compiled PDF files back with PdfKit (page count, title, language, dates, media box, text). The stages behind the
compiler (parser, theme, layout, renderer) are documented dependencies and are used for real; nothing is mocked. Tests
that touch the file system work in a scratch folder of the Shared Package FileScope (`ScratchDirectory`), whose scope is
the one that the tests hand to the library, and delete what they create. Failures of the destination are provoked with
real conditions, not mocks: a destination that is an existing folder, and a stream whose write throws.

### Test Environment

No setup beyond the standard test runner. The tests need no network and no installed fonts.

### Acceptance Criteria

All scenarios below pass on every target framework. Misuse that is not rejected with the documented exception, output
that differs between two runs on the same runtime, a date in the file that nobody asked for, a file that is replaced or
damaged after a failed compilation or write, a temporary file left behind, a closed stream, or a diagnostic out of the
order of the stages is a failure.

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
- `PrintMarkCompiler_Compile_FilePath_WritesOnlyAfterSuccess`: a failed call (duplicate names) leaves an existing file
  untouched and a successful call replaces it with a PDF file.
- `PrintMarkCompiler_Compile_FilePath_Success_LeavesOnlyTheDestinationFile`: after a successful write the folder holds
  only the destination, which equals the byte array overload (the temporary file is gone).
- `PrintMarkCompiler_Compile_FilePath_FailedWrite_LeavesDestinationUntouchedAndNoTemporaryFile`: the destination is an
  existing folder, which cannot be replaced by a file; the `IOException` or `UnauthorizedAccessException` reaches the
  caller, the folder and its content are intact, and no temporary file is left in the parent folder.
- `PrintMarkCompiler_Compile_FilePath_MissingFolder_CreatesFolders`: the scope creates the missing folders of the
  output path and the file is written below them.
- `PrintMarkCompiler_Compile_MissingOutput_ThrowsArgumentExceptionsAndWritesNothing`: a null stream, a null path, an
  empty path, a white-space path, and a read-only stream are rejected with the documented exception types naming
  `output` or `outputPath`, and the read-only stream is untouched.

#### Sources and options

- `PrintMarkCompiler_Compile_InvalidSources_ThrowArgumentExceptions`: null, empty, a null entry, and repeated names (the
  message names the repeated name), and a null stream.
- `PrintMarkCompiler_MarkdownSource_Construction_ValidatesAndComparesByValue`: argument validation, value equality, and
  a byte order mark that is honored when reading a file through a scope; a null scope, a null path, and an empty path
  are rejected.
- `PrintMarkCompiler_Compile_MissingOutput_ThrowsArgumentExceptionsAndWritesNothing`: a null stream, a null scope, a
  null, empty, or white-space path, and a read-only stream are rejected with exceptions that name the argument.
- `PrintMarkCompiler_CompileOptions_Defaults_AreDocumented`: every default.
- `PrintMarkCompiler_Constructor_InvalidOptions_ThrowsArgumentException`: empty title, bad language tags, a null
  keyword, and an undefined paper size are rejected, naming the options parameter.
- `PrintMarkCompiler_Constructor_ValidOptions_AreAccepted`: no options, and a range of language tags, including one with
  surrounding spaces, which the file records trimmed.
- `PrintMarkCompiler_CompileOptions_Keywords_AreCopiedWhenSet`: the options keep their own copy of the keyword list, and
  a null list is rejected.
- `PrintMarkCompiler_Constructor_Keywords_AreCopied`: changing the list afterwards does not change the output.
- `PrintMarkCompiler_Compile_CompressStreamsOff_GivesLargerFileWithSameContent`: a larger file with the same text.
- `PrintMarkCompiler_Compile_Title_IsChosenInDocumentedOrder`: option, first level-1 heading (white space folded,
  formatting dropped), name of the first source without folder and extension, then `Untitled`.

#### Diagnostics and accessibility

- `PrintMarkCompiler_Diagnostic_Construction_CarriesFieldsAndHasValueEquality`: fields are readable; equal values are
  equal and a different line is not.
- `PrintMarkCompiler_DiagnosticCodes_AllCodes_AreWellFormedAndUnique`: one document for each kind of problem that a
  caller can cause (table, image, HTML block, inline HTML, footnote, unsupported link, nesting beyond the limit, an
  unencodable character, and no content) is compiled; each reports exactly its own code, every code has the shape `PM`
  and four digits, and no two kinds share a code. (The codes `PM0010` and `PM0011` cannot be caused through the public
  API; the renderer's and the accessibility check's own tests cover them.)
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

#### Determinism

- `PrintMarkCompiler_Compile_ConcurrentCalls_GiveIdenticalOutput`: eight parallel compilations with one compiler give
  the same bytes.
- `PrintMarkCompiler_Compile_CreationDate_IsOnlyWrittenWhenGiven`: no dates without the option; the given date in the
  file when given. Identical bytes are promised per runtime only: the scenarios run on each target framework, so each
  runtime proves its own identity (see the system verification for the cross-runtime position).
