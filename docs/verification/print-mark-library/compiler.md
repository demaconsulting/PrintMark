## Compiler Verification

This document describes the unit-level verification strategy for the `Compiler` unit.

### Verification Approach

The unit is verified by unit tests in `PrintMarkCompilerTests.cs` that use the public API (`PrintMarkCompiler`,
`CompileOptions`, `CompileResult`, `MarkdownSource`, `Diagnostic`) and the internal accessibility check, and read the
compiled PDF files back with PdfKit (page count, title, language, dates, media box, text). The stages behind the
compiler (parser, theme, layout, renderer) are documented dependencies and are used for real; nothing is mocked. Tests
that touch the file system use unique names in the temporary folder of the operating system and delete what they create.

### Test Environment

No setup beyond the standard test runner. The tests need no network and no installed fonts.

### Acceptance Criteria

All scenarios below pass on every target framework. Misuse that is not rejected with the documented exception, output
that differs between two runs, a date in the file that nobody asked for, a file that is replaced after a failed
compilation, a closed stream, or a diagnostic out of the order of the stages is a failure.

### Test Scenarios

#### Pipeline and outputs

- `PrintMarkCompiler_Compile_Sources_RunsPipelineAndReportsPageCount`: a document with a table and many paragraphs gives
  a file whose page count equals the page count of the result, with the parser warning first.
- `PrintMarkCompiler_Compile_LayoutOptions_ChangeTheOutput`: paper size, justification, and heading numbers each change
  the output, and A4 gives the A4 media box.
- `PrintMarkCompiler_Compile_Stream_WritesFileAndLeavesStreamOpen`: the stream overload writes the same bytes as the
  byte array overload and leaves the stream open.
- `PrintMarkCompiler_Compile_FilePath_WritesOnlyAfterSuccess`: a failed call leaves an existing file untouched and a
  successful call replaces it with a PDF file.
- `PrintMarkCompiler_Compile_FilePath_MissingFolder_ThrowsDirectoryNotFoundException`: the .NET exception reaches the
  caller.

#### Sources and options

- `PrintMarkCompiler_Compile_InvalidSources_ThrowArgumentExceptions`: null, empty, a null entry, and repeated names (the
  message names the repeated name), and a null stream.
- `PrintMarkCompiler_MarkdownSource_Construction_ValidatesAndComparesByValue`: argument validation, value equality, and
  a byte order mark that is honored when reading a file.
- `PrintMarkCompiler_CompileOptions_Defaults_AreDocumented`: every default.
- `PrintMarkCompiler_Constructor_InvalidOptions_ThrowsArgumentException`: empty title, bad language tags, a null
  keyword, and an undefined paper size are rejected, naming the options parameter.
- `PrintMarkCompiler_Constructor_ValidOptions_AreAccepted`: no options, and a range of language tags, including one with
  surrounding spaces, which the file records trimmed.
- `PrintMarkCompiler_Constructor_Keywords_AreCopied`: changing the list afterwards does not change the output.
- `PrintMarkCompiler_Compile_CompressStreamsOff_GivesLargerFileWithSameContent`: a larger file with the same text.
- `PrintMarkCompiler_Compile_Title_IsChosenInDocumentedOrder`: option, first level-1 heading (white space folded,
  formatting dropped), name of the first source without folder and extension, then `Untitled`.

#### Diagnostics and accessibility

- `PrintMarkCompiler_Diagnostic_Construction_CarriesFieldsAndHasValueEquality`: fields are readable; equal values are
  equal and a different line is not.
- `PrintMarkCompiler_DiagnosticCodes_AllCodes_AreWellFormedAndUnique`: every code constant has the shape `PM` and four
  digits and no two kinds share a code (found by reflection, so a code added later is checked automatically).
- `PrintMarkCompiler_CompileResult_Success_IsFalseOnlyForErrors`: notes and warnings do not fail a compilation, an error
  does.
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
  file when given.
